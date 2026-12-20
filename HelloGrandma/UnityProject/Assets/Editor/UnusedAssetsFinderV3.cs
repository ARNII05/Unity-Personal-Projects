#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Conservative asset-usage audit for Hello Grandma.
/// Generates reports only. It never moves, renames, or deletes assets.
///
/// Install under Assets/Editor and run:
/// Tools > Hello Grandma > Analyze Asset Usage (Safe V3)
/// </summary>
public static class UnusedAssetsFinderV3
{
    private const string AssetsReportName = "UnusedAssetsReport_v3.csv";
    private const string FoldersReportName = "UnusedFoldersReport_v3.csv";
    private const string SummaryReportName = "UnusedAssetsAnalysis_v3.txt";

    private const string InUse = "EN USO";
    private const string Referenced = "REFERENCIADO (NO ALCANZABLE DESDE ESCENAS)";
    private const string NoReferences = "SIN REFERENCIAS DETECTADAS";
    private const string ManualReview = "REVISIÓN MANUAL";

    private static readonly HashSet<string> ProtectedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Editor",
        "Fonts",
        "Plugins",
        "Settings",
        "TextMesh Pro",
        "StreamingAssets",
        "AddressableAssetsData",
        "Gizmos"
    };

    private static readonly HashSet<string> CodeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".js", ".dll", ".asmdef", ".asmref"
    };

    private static readonly Regex ResourceLoadRegex = new(
        @"\bResources\s*\.\s*Load(?:All|Async)?\s*(?:<[^>]+>)?\s*\(\s*(?<arg>[^,\)]*)",
        RegexOptions.Compiled);

    private static readonly Regex AssetDatabaseLoadRegex = new(
        @"\bAssetDatabase\s*\.\s*LoadAssetAtPath(?:<[^>]+>)?\s*\(\s*(?<arg>[^,\)]*)",
        RegexOptions.Compiled);

    private static readonly Regex LiteralStringRegex = new(
        "^\\s*@?\"(?<value>(?:\\\\.|[^\"\\\\])*)\"\\s*$",
        RegexOptions.Compiled);

    private static readonly Regex GuidRegex = new(
        @"\b[0-9a-fA-F]{32}\b",
        RegexOptions.Compiled);

    private sealed class AssetRow
    {
        public string Path;
        public string Status;
        public string Reason;
        public long Size;
        public bool HasAnalysisError;
        public readonly HashSet<string> Evidence = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ReferencedBy = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class CodeLoadFinding
    {
        public string SourcePath;
        public string Expression;
        public string Kind;
        public bool IsStatic;
        public string Resolution;
    }

    [MenuItem("Tools/Hello Grandma/Analyze Asset Usage (Safe V3)")]
    public static void Analyze()
    {
        try
        {
            RunAnalysis();
        }
        catch (OperationCanceledException)
        {
            Debug.Log("Hello Grandma - análisis cancelado. No se ha movido ni borrado ningún recurso.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "Hello Grandma - Asset Audit",
                "El análisis no se ha completado. No se ha movido ni borrado ningún recurso.\n\n" + exception.Message,
                "Aceptar");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static void RunAnalysis()
    {
        string projectPath = Directory.GetParent(Application.dataPath).FullName;

        string[] allAssetPaths = AssetDatabase.GetAllAssetPaths()
            .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))
            .Where(path => !AssetDatabase.IsValidFolder(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        HashSet<string> assetPathSet = new(allAssetPaths, StringComparer.OrdinalIgnoreCase);

        EditorBuildSettingsScene[] enabledScenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled && !string.IsNullOrWhiteSpace(scene.path))
            .ToArray();

        if (enabledScenes.Length == 0)
        {
            throw new InvalidOperationException(
                "No hay escenas habilitadas en Build Settings. Se cancela el análisis para evitar resultados engañosos.");
        }

        Dictionary<string, AssetRow> rows = allAssetPaths.ToDictionary(
            path => path,
            path => new AssetRow { Path = path, Size = GetFileSize(projectPath, path) },
            StringComparer.OrdinalIgnoreCase);

        // 1. Build a reverse reference index from every asset.
        // This distinguishes assets with no incoming references from assets
        // referenced by orphan prefabs/ScriptableObjects.
        for (int i = 0; i < allAssetPaths.Length; i++)
        {
            string sourcePath = allAssetPaths[i];
            ShowProgress("Indexando referencias", sourcePath, i, allAssetPaths.Length);

            try
            {
                string[] dependencies = AssetDatabase.GetDependencies(sourcePath, false);
                foreach (string dependency in dependencies)
                {
                    if (assetPathSet.Contains(dependency) &&
                        !string.Equals(sourcePath, dependency, StringComparison.OrdinalIgnoreCase))
                    {
                        rows[dependency].ReferencedBy.Add(sourcePath);
                    }
                }
            }
            catch (Exception exception)
            {
                rows[sourcePath].HasAnalysisError = true;
                rows[sourcePath].Reason = "No se pudieron leer sus dependencias: " + exception.Message;
            }
        }

        // 2. Calculate reachability from enabled Build Settings scenes.
        HashSet<string> sceneReachable = new(StringComparer.OrdinalIgnoreCase);
        List<string> sceneErrors = new();

        for (int i = 0; i < enabledScenes.Length; i++)
        {
            EditorBuildSettingsScene scene = enabledScenes[i];
            ShowProgress("Analizando escenas", scene.path, i, enabledScenes.Length);

            if (!File.Exists(Path.Combine(projectPath, scene.path)))
            {
                sceneErrors.Add("No se encontró la escena habilitada: " + scene.path);
                continue;
            }

            try
            {
                foreach (string dependency in AssetDatabase.GetDependencies(scene.path, true))
                {
                    if (assetPathSet.Contains(dependency))
                    {
                        sceneReachable.Add(dependency);
                        rows[dependency].Evidence.Add("Dependencia de la escena: " + scene.path);
                    }
                }

                if (assetPathSet.Contains(scene.path))
                {
                    sceneReachable.Add(scene.path);
                    rows[scene.path].Evidence.Add("Escena habilitada en Build Settings");
                }
            }
            catch (Exception exception)
            {
                sceneErrors.Add("Error leyendo " + scene.path + ": " + exception.Message);
            }
        }

        // An incomplete scene scan makes negative conclusions unsafe.
        if (sceneErrors.Count > 0)
        {
            throw new InvalidOperationException(
                "No se puede generar un informe fiable porque alguna escena habilitada no se ha podido analizar:\n" +
                string.Join("\n", sceneErrors));
        }

        // 3. Scan C# for common runtime loading patterns.
        List<CodeLoadFinding> codeFindings = new();
        bool hasDynamicResourcesLoads = false;
        bool hasDynamicAssetDatabaseLoads = false;
        bool hasAssetBundleUsage = false;
        bool hasAddressablesCodeUsage = false;

        string[] sourceFiles = allAssetPaths
            .Where(path => string.Equals(Path.GetExtension(path), ".cs", StringComparison.OrdinalIgnoreCase))
            .Where(path => !string.Equals(Path.GetFileName(path), "UnusedAssetsFinderV3.cs", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        for (int i = 0; i < sourceFiles.Length; i++)
        {
            string sourcePath = sourceFiles[i];
            ShowProgress("Revisando cargas desde código", sourcePath, i, sourceFiles.Length);

            string sourceText;
            try
            {
                sourceText = File.ReadAllText(Path.Combine(projectPath, sourcePath));
            }
            catch (Exception exception)
            {
                codeFindings.Add(new CodeLoadFinding
                {
                    SourcePath = sourcePath,
                    Expression = "No se pudo leer el archivo: " + exception.Message,
                    Kind = "LECTURA DE CÓDIGO",
                    IsStatic = false
                });
                continue;
            }

            ScanLoadCalls(sourcePath, sourceText, ResourceLoadRegex, "Resources.Load", true,
                codeFindings, ref hasDynamicResourcesLoads, rows, assetPathSet);

            ScanLoadCalls(sourcePath, sourceText, AssetDatabaseLoadRegex, "AssetDatabase.LoadAssetAtPath", false,
                codeFindings, ref hasDynamicAssetDatabaseLoads, rows, assetPathSet);

            if (Regex.IsMatch(sourceText, @"\bAssetBundle\b"))
                hasAssetBundleUsage = true;

            if (Regex.IsMatch(sourceText, @"\bAddressables\b"))
                hasAddressablesCodeUsage = true;
        }

        // 4. Addressables entries are GUID-based rather than ordinary object
        // references. Read the generated Addressables data files and map GUIDs
        // back to asset paths using their .meta files.
        bool hasAddressablesData = ScanAddressablesData(projectPath, allAssetPaths, rows);
        bool hasAddressablesUsage = hasAddressablesData && hasAddressablesCodeUsage;

        // 5. Classify. Positive evidence always wins.
        foreach (AssetRow row in rows.Values)
        {
            if (sceneReachable.Contains(row.Path) || row.Evidence.Count > 0)
            {
                row.Status = InUse;
                row.Reason = "Dependencia de una escena habilitada, carga estática reconocida o entrada de Addressables.";
                continue;
            }

            if (row.HasAnalysisError)
            {
                row.Status = ManualReview;
                row.Reason = row.Reason ?? "No se pudo completar el análisis de dependencias de este recurso.";
                continue;
            }

            if (IsInsideResourcesFolder(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = hasDynamicResourcesLoads
                    ? "Está en Resources y se han detectado cargas dinámicas que el análisis estático no puede resolver."
                    : "Está en Resources; puede cargarse en tiempo de ejecución aunque no tenga referencias serializadas.";
                continue;
            }

            if (IsInProtectedFolder(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = "Pertenece a una carpeta protegida de Unity o de un plugin.";
                continue;
            }

            string extension = Path.GetExtension(row.Path);
            if (CodeExtensions.Contains(extension))
            {
                row.Status = ManualReview;
                row.Reason = "Código o configuración de compilación; no se propone eliminarlo mediante este análisis.";
                continue;
            }

            if (string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                row.Status = ManualReview;
                row.Reason = "Escena no habilitada; puede cargarse desde código o utilizarse durante pruebas.";
                continue;
            }

            if (hasDynamicAssetDatabaseLoads || hasAssetBundleUsage)
            {
                row.Status = ManualReview;
                row.Reason = "Hay mecanismos de carga por ruta o AssetBundle; no se puede descartar su uso con seguridad.";
                continue;
            }

            if (row.ReferencedBy.Count > 0)
            {
                row.Status = Referenced;
                row.Reason = "Está referenciado por otro asset, pero no se ha encontrado una ruta desde las escenas habilitadas.";
                continue;
            }

            if (hasAddressablesUsage)
            {
                row.Status = ManualReview;
                row.Reason = "Se utiliza Addressables desde código; no se puede descartar que este recurso se cargue dinámicamente.";
                continue;
            }

            row.Status = NoReferences;
            row.Reason = "No se han encontrado referencias desde otros assets, escenas habilitadas ni cargas estáticas reconocidas.";
        }

        string assetsReportPath = Path.Combine(projectPath, AssetsReportName);
        string foldersReportPath = Path.Combine(projectPath, FoldersReportName);
        string summaryReportPath = Path.Combine(projectPath, SummaryReportName);

        WriteAssetsReport(rows.Values, assetsReportPath);
        WriteFoldersReport(rows, foldersReportPath);
        WriteSummaryReport(
            enabledScenes,
            codeFindings,
            hasDynamicResourcesLoads,
            hasDynamicAssetDatabaseLoads,
            hasAssetBundleUsage,
            hasAddressablesData,
            hasAddressablesCodeUsage,
            rows.Values,
            summaryReportPath);

        EditorUtility.ClearProgressBar();

        int inUseCount = rows.Values.Count(row => row.Status == InUse);
        int referencedCount = rows.Values.Count(row => row.Status == Referenced);
        int noReferencesCount = rows.Values.Count(row => row.Status == NoReferences);
        int manualCount = rows.Values.Count(row => row.Status == ManualReview);
        double noReferencesMb = rows.Values.Where(row => row.Status == NoReferences)
            .Sum(row => row.Size) / (1024.0 * 1024.0);

        Debug.Log(
            "Hello Grandma - análisis V3 completado.\n" +
            "En uso: " + inUseCount + "\n" +
            "Referenciados fuera de escenas: " + referencedCount + "\n" +
            "Sin referencias detectadas: " + noReferencesCount + " (" +
            noReferencesMb.ToString("F2", CultureInfo.InvariantCulture) + " MB)\n" +
            "Revisión manual: " + manualCount + "\n" +
            "Informe: " + assetsReportPath);

        EditorUtility.DisplayDialog(
            "Hello Grandma - Asset Audit",
            "Análisis V3 completado.\n\n" +
            "En uso: " + inUseCount + "\n" +
            "Referenciados fuera de escenas: " + referencedCount + "\n" +
            "Sin referencias detectadas: " + noReferencesCount + "\n" +
            "Revisión manual: " + manualCount + "\n\n" +
            "Se han generado tres informes en la raíz del proyecto. No se ha movido ni borrado ningún archivo.",
            "Aceptar");

        EditorUtility.RevealInFinder(assetsReportPath);
    }

    private static void ShowProgress(string title, string detail, int index, int total)
    {
        float progress = (float)index / Math.Max(1, total);
        if (EditorUtility.DisplayCancelableProgressBar(
                "Hello Grandma - Asset Audit",
                title + ": " + detail,
                progress))
        {
            throw new OperationCanceledException();
        }
    }

    private static void ScanLoadCalls(
        string sourcePath,
        string sourceText,
        Regex callRegex,
        string kind,
        bool isResourcesLoad,
        List<CodeLoadFinding> findings,
        ref bool hasDynamicLoads,
        Dictionary<string, AssetRow> rows,
        HashSet<string> allAssetPaths)
    {
        foreach (Match match in callRegex.Matches(sourceText))
        {
            string expression = match.Groups["arg"].Value.Trim();
            if (string.IsNullOrWhiteSpace(expression))
                continue;

            if (!TryReadStringLiteral(expression, out string literal))
            {
                hasDynamicLoads = true;
                findings.Add(new CodeLoadFinding
                {
                    SourcePath = sourcePath,
                    Expression = expression,
                    Kind = kind,
                    IsStatic = false,
                    Resolution = "Carga dinámica: requiere revisión manual."
                });
                continue;
            }

            CodeLoadFinding finding = new()
            {
                SourcePath = sourcePath,
                Expression = literal,
                Kind = kind,
                IsStatic = true
            };

            if (isResourcesLoad)
            {
                List<string> matches = ResolveResourcesPath(literal, allAssetPaths);
                finding.Resolution = matches.Count == 0
                    ? "No se encontró coincidencia en Assets/**/Resources."
                    : string.Join("; ", matches);

                foreach (string path in matches)
                    rows[path].Evidence.Add("Carga estática Resources.Load desde " + sourcePath + " (" + literal + ")");
            }
            else
            {
                string normalized = NormalizeAssetPath(literal);
                string matchedPath = allAssetPaths.FirstOrDefault(path =>
                    string.Equals(NormalizeAssetPath(path), normalized, StringComparison.OrdinalIgnoreCase));

                finding.Resolution = matchedPath ?? "No se encontró coincidencia exacta en Assets.";
                if (matchedPath != null)
                    rows[matchedPath].Evidence.Add("Carga estática AssetDatabase.LoadAssetAtPath desde " + sourcePath);
            }

            findings.Add(finding);
        }
    }

    private static bool ScanAddressablesData(
        string projectPath,
        IEnumerable<string> assetPaths,
        Dictionary<string, AssetRow> rows)
    {
        const string addressablesFolder = "Assets/AddressableAssetsData";
        if (!AssetDatabase.IsValidFolder(addressablesFolder))
            return false;

        Dictionary<string, string> guidToPath = new(StringComparer.OrdinalIgnoreCase);

        foreach (string assetPath in assetPaths)
        {
            string metaPath = Path.Combine(projectPath, assetPath + ".meta");
            if (!File.Exists(metaPath))
                continue;

            Match guidMatch = Regex.Match(File.ReadAllText(metaPath), @"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$");
            if (guidMatch.Success)
                guidToPath[guidMatch.Groups[1].Value] = assetPath;
        }

        string absoluteFolder = Path.Combine(projectPath, addressablesFolder);
        if (!Directory.Exists(absoluteFolder))
            return true;

        foreach (string file in Directory.GetFiles(absoluteFolder, "*.*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                continue;

            string content;
            try
            {
                content = File.ReadAllText(file);
            }
            catch
            {
                continue;
            }

            foreach (Match match in GuidRegex.Matches(content))
            {
                if (guidToPath.TryGetValue(match.Value, out string assetPath))
                    rows[assetPath].Evidence.Add("GUID encontrado en datos de Addressables: " + Path.GetRelativePath(projectPath, file).Replace('\\', '/'));
            }
        }

        return true;
    }

    private static bool TryReadStringLiteral(string expression, out string value)
    {
        Match match = LiteralStringRegex.Match(expression);
        if (!match.Success)
        {
            value = null;
            return false;
        }

        value = match.Groups["value"].Value
            .Replace("\\\"", "\"")
            .Replace("\\\\", "\\");
        return true;
    }

    private static List<string> ResolveResourcesPath(string resourcePath, HashSet<string> allAssetPaths)
    {
        string normalized = NormalizeResourcePath(resourcePath);
        List<string> matches = new();

        foreach (string assetPath in allAssetPaths)
        {
            foreach (string relativePath in GetResourcesRelativePaths(assetPath))
            {
                if (string.Equals(NormalizeResourcePath(relativePath), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(assetPath);
                    break;
                }
            }
        }

        return matches;
    }

    private static IEnumerable<string> GetResourcesRelativePaths(string assetPath)
    {
        string[] segments = assetPath.Replace('\\', '/').Split('/');
        for (int i = 0; i < segments.Length - 1; i++)
        {
            if (string.Equals(segments[i], "Resources", StringComparison.OrdinalIgnoreCase))
                yield return string.Join("/", segments.Skip(i + 1));
        }
    }

    private static string NormalizeResourcePath(string path)
    {
        string normalized = (path ?? string.Empty).Trim().Replace('\\', '/').TrimStart('/');
        string extension = Path.GetExtension(normalized);
        if (!string.IsNullOrEmpty(extension))
            normalized = normalized.Substring(0, normalized.Length - extension.Length);
        return normalized.TrimEnd('/');
    }

    private static string NormalizeAssetPath(string path)
    {
        return (path ?? string.Empty).Trim().Replace('\\', '/').TrimStart('/');
    }

    private static bool IsInsideResourcesFolder(string assetPath)
    {
        return assetPath.Replace('\\', '/').Split('/')
            .Any(segment => string.Equals(segment, "Resources", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsInProtectedFolder(string assetPath)
    {
        return assetPath.Replace('\\', '/').Split('/')
            .Any(segment => ProtectedFolderNames.Contains(segment));
    }

    private static void WriteAssetsReport(IEnumerable<AssetRow> assetRows, string outputPath)
    {
        StringBuilder builder = new();
        AppendCsvRow(builder, "Ruta", "Estado", "Tamaño (MB)", "Motivo", "Referenciado por", "Evidencias");

        foreach (AssetRow row in assetRows
                     .OrderBy(row => row.Status)
                     .ThenBy(row => row.Path, StringComparer.OrdinalIgnoreCase))
        {
            AppendCsvRow(
                builder,
                row.Path,
                row.Status,
                ToMb(row.Size),
                row.Reason ?? string.Empty,
                string.Join(" | ", row.ReferencedBy.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)),
                string.Join(" | ", row.Evidence.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)));
        }

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(true));
    }

    private static void WriteFoldersReport(Dictionary<string, AssetRow> rows, string outputPath)
    {
        string[] folders = AssetDatabase.GetAllAssetPaths()
            .Where(AssetDatabase.IsValidFolder)
            .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        StringBuilder builder = new();
        AppendCsvRow(builder, "Carpeta", "Estado", "Total archivos", "En uso",
            "Referenciados fuera de escenas", "Sin referencias detectadas", "Revisión manual", "Tamaño total (MB)");

        foreach (string folder in folders)
        {
            string prefix = folder.TrimEnd('/') + "/";
            AssetRow[] contained = rows.Values
                .Where(row => row.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (contained.Length == 0)
                continue;

            int used = contained.Count(row => row.Status == InUse);
            int referenced = contained.Count(row => row.Status == Referenced);
            int noReferences = contained.Count(row => row.Status == NoReferences);
            int manual = contained.Count(row => row.Status == ManualReview);

            string status;
            if (manual > 0)
                status = ManualReview;
            else if (noReferences == contained.Length)
                status = NoReferences;
            else if (used == contained.Length)
                status = InUse;
            else
                status = "CONTENIDO MIXTO";

            AppendCsvRow(
                builder,
                folder,
                status,
                contained.Length.ToString(CultureInfo.InvariantCulture),
                used.ToString(CultureInfo.InvariantCulture),
                referenced.ToString(CultureInfo.InvariantCulture),
                noReferences.ToString(CultureInfo.InvariantCulture),
                manual.ToString(CultureInfo.InvariantCulture),
                ToMb(contained.Sum(row => row.Size)));
        }

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(true));
    }

    private static void WriteSummaryReport(
        EditorBuildSettingsScene[] enabledScenes,
        List<CodeLoadFinding> codeFindings,
        bool hasDynamicResourcesLoads,
        bool hasDynamicAssetDatabaseLoads,
        bool hasAssetBundleUsage,
        bool hasAddressablesData,
        bool hasAddressablesCodeUsage,
        IEnumerable<AssetRow> rows,
        string outputPath)
    {
        AssetRow[] allRows = rows.ToArray();
        StringBuilder builder = new();

        builder.AppendLine("HELLO GRANDMA - INFORME DE ANÁLISIS DE RECURSOS V3");
        builder.AppendLine("Generado: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        builder.AppendLine();
        builder.AppendLine("SEGURIDAD:");
        builder.AppendLine("- Este análisis no mueve, renombra ni borra archivos.");
        builder.AppendLine("- 'SIN REFERENCIAS DETECTADAS' no demuestra que un archivo sea innecesario.");
        builder.AppendLine("- Conserva siempre los archivos .meta al mover recursos dentro de Unity.");
        builder.AppendLine();

        builder.AppendLine("ESCENAS HABILITADAS EN BUILD SETTINGS:");
        foreach (EditorBuildSettingsScene scene in enabledScenes)
            builder.AppendLine("- " + scene.path);

        builder.AppendLine();
        builder.AppendLine("MECANISMOS DE CARGA DETECTADOS:");
        builder.AppendLine("- Resources.Load dinámico: " + YesNo(hasDynamicResourcesLoads));
        builder.AppendLine("- AssetDatabase.LoadAssetAtPath dinámico: " + YesNo(hasDynamicAssetDatabaseLoads));
        builder.AppendLine("- Uso de AssetBundle en C#: " + YesNo(hasAssetBundleUsage));
        builder.AppendLine("- Carpeta de datos Addressables presente: " + YesNo(hasAddressablesData));
        builder.AppendLine("- Referencias a Addressables en código: " + YesNo(hasAddressablesCodeUsage));

        builder.AppendLine();
        builder.AppendLine("CARGAS DETECTADAS EN C#:");
        if (codeFindings.Count == 0)
        {
            builder.AppendLine("- No se detectaron llamadas Resources.Load* ni AssetDatabase.LoadAssetAtPath.");
        }
        else
        {
            foreach (CodeLoadFinding finding in codeFindings)
            {
                builder.AppendLine("- [" + finding.Kind + "] " + finding.SourcePath);
                builder.AppendLine("  Expresión: " + finding.Expression);
                builder.AppendLine("  Tipo: " + (finding.IsStatic ? "Estática" : "Dinámica / manual"));
                if (!string.IsNullOrWhiteSpace(finding.Resolution))
                    builder.AppendLine("  Resolución: " + finding.Resolution);
            }
        }

        builder.AppendLine();
        builder.AppendLine("RESUMEN:");
        builder.AppendLine("- En uso: " + allRows.Count(row => row.Status == InUse));
        builder.AppendLine("- Referenciados fuera de escenas: " + allRows.Count(row => row.Status == Referenced));
        builder.AppendLine("- Sin referencias detectadas: " + allRows.Count(row => row.Status == NoReferences));
        builder.AppendLine("- Revisión manual: " + allRows.Count(row => row.Status == ManualReview));

        builder.AppendLine();
        builder.AppendLine("LIMITACIONES:");
        builder.AppendLine("- La alcanzabilidad principal parte de las escenas habilitadas en Build Settings.");
        builder.AppendLine("- El índice de referencias incluye referencias entre assets aunque el asset de origen no se use en una escena.");
        builder.AppendLine("- No ejecuta el juego ni simula todos los caminos de código.");
        builder.AppendLine("- No resuelve nombres construidos con variables, interpolación, enums o concatenaciones.");
        builder.AppendLine("- Las búsquedas de llamadas C# son análisis textual: pueden encontrar llamadas en comentarios o no reconocer expresiones complejas.");
        builder.AppendLine("- Resources, cargas dinámicas de Addressables/AssetBundle, escenas no habilitadas, código y carpetas protegidas requieren comprobación manual.");
        builder.AppendLine("- Los recursos cargados por reflexión, plugins nativos o herramientas externas pueden no aparecer como dependencias.");
        builder.AppendLine("- Antes de borrar candidatos, crea una copia o commit y prueba el juego en Unity.");

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(true));
    }

    private static string YesNo(bool value) => value ? "Sí" : "No";

    private static void AppendCsvRow(StringBuilder builder, params string[] values)
    {
        builder.AppendLine(string.Join(",", values.Select(CsvEscape)));
    }

    private static string CsvEscape(string value)
    {
        string safe = value ?? string.Empty;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }

    private static string ToMb(long bytes)
    {
        return (bytes / (1024.0 * 1024.0)).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static long GetFileSize(string projectPath, string assetPath)
    {
        try
        {
            string absolutePath = Path.Combine(projectPath, assetPath);
            return File.Exists(absolutePath) ? new FileInfo(absolutePath).Length : 0L;
        }
        catch
        {
            return 0L;
        }
    }
}
#endif
