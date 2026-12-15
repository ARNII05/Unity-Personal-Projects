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
/// This tool ONLY writes CSV/TXT reports. It never moves, renames, or deletes assets.
/// Add this file under Assets/Editor, then run:
/// Tools > Hello Grandma > Analyze Asset Usage (Safe V2)
/// </summary>
public static class UnusedAssetsFinderV2
{
    private const string AssetsReportName = "UnusedAssetsReport_v2.csv";
    private const string FoldersReportName = "UnusedFoldersReport_v2.csv";
    private const string SummaryReportName = "UnusedAssetsAnalysis_v2.txt";

    private const string InUse = "EN USO";
    private const string LikelyUnused = "PROBABLEMENTE SIN USO";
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

    private sealed class CodeLoadFinding
    {
        public string SourcePath;
        public string Expression;
        public string Kind;
        public bool IsStatic;
        public string ResolvedPath;
    }

    private sealed class AssetRow
    {
        public string Path;
        public string Status;
        public string Reason;
        public long Size;
        public readonly HashSet<string> Evidence = new(StringComparer.OrdinalIgnoreCase);
    }

    [MenuItem("Tools/Hello Grandma/Analyze Asset Usage (Safe V2)")]
    public static void Analyze()
    {
        try
        {
            RunAnalysis();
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
                "No hay escenas habilitadas en Build Settings. Se cancela el análisis para evitar clasificar todo el proyecto como sin uso.");
        }

        Dictionary<string, AssetRow> rows = allAssetPaths.ToDictionary(
            path => path,
            path => new AssetRow
            {
                Path = path,
                Size = GetFileSize(path)
            },
            StringComparer.OrdinalIgnoreCase);

        HashSet<string> sceneReachableAssets = new(StringComparer.OrdinalIgnoreCase);
        List<string> sceneErrors = new();

        // 1. Reachability starts only from scenes enabled in Build Settings.
        for (int i = 0; i < enabledScenes.Length; i++)
        {
            EditorBuildSettingsScene scene = enabledScenes[i];
            EditorUtility.DisplayProgressBar(
                "Hello Grandma - Asset Audit",
                "Calculando dependencias de " + scene.path,
                (float)i / Math.Max(1, enabledScenes.Length));

            if (!File.Exists(Path.Combine(projectPath, scene.path)))
            {
                sceneErrors.Add("No se encontró la escena habilitada: " + scene.path);
                continue;
            }

            try
            {
                foreach (string dependency in AssetDatabase.GetDependencies(scene.path, true))
                {
                    if (!assetPathSet.Contains(dependency))
                        continue;

                    sceneReachableAssets.Add(dependency);
                    rows[dependency].Evidence.Add("Dependencia de la escena: " + scene.path);
                }

                if (assetPathSet.Contains(scene.path))
                {
                    sceneReachableAssets.Add(scene.path);
                    rows[scene.path].Evidence.Add("Escena habilitada en Build Settings");
                }
            }
            catch (Exception exception)
            {
                sceneErrors.Add("Error leyendo " + scene.path + ": " + exception.Message);
            }
        }

        if (sceneErrors.Count == enabledScenes.Length)
        {
            throw new InvalidOperationException(
                "No se pudo analizar ninguna de las escenas habilitadas. Revisa Build Settings antes de continuar.\n" +
                string.Join("\n", sceneErrors));
        }

        // 2. Scan C# sources for Resources.Load* and AssetDatabase.LoadAssetAtPath.
        List<CodeLoadFinding> codeFindings = new();
        bool hasDynamicResourcesLoads = false;
        bool hasDynamicAssetDatabaseLoads = false;
        bool hasAddressablesOrAssetBundles = false;
        List<string> addressablesSources = new();

        string[] sourceFiles = allAssetPaths
            .Where(path => string.Equals(Path.GetExtension(path), ".cs", StringComparison.OrdinalIgnoreCase))
            // Do not inspect this analyser's own detection rules as if they were game code.
            .Where(path => !string.Equals(Path.GetFileName(path), "UnusedAssetsFinderV2.cs", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        for (int i = 0; i < sourceFiles.Length; i++)
        {
            string sourcePath = sourceFiles[i];
            EditorUtility.DisplayProgressBar(
                "Hello Grandma - Asset Audit",
                "Revisando cargas desde código: " + sourcePath,
                (float)i / Math.Max(1, sourceFiles.Length));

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

            if (Regex.IsMatch(sourceText, @"\b(Addressables|AssetBundle)\b"))
            {
                hasAddressablesOrAssetBundles = true;
                addressablesSources.Add(sourcePath);
            }
        }

        // 3. Decide statuses. A positive reference always wins over a warning/protection rule.
        foreach (AssetRow row in rows.Values)
        {
            if (sceneReachableAssets.Contains(row.Path) || row.Evidence.Count > 0)
            {
                row.Status = InUse;
                row.Reason = "Referencia encontrada desde una escena habilitada o una carga estática resuelta.";
                continue;
            }

            if (IsInsideResourcesFolder(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = hasDynamicResourcesLoads
                    ? "Está dentro de Resources y hay llamadas Resources.Load* dinámicas que no se pueden resolver de forma segura en un análisis estático."
                    : "Está dentro de Resources; se conserva para comprobación manual por su posible carga en tiempo de ejecución.";
                continue;
            }

            if (IsInProtectedFolder(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = "Pertenece a una carpeta protegida (Editor, Fonts, Plugins, Settings, TextMesh Pro, StreamingAssets, Addressables o Gizmos).";
                continue;
            }

            string extension = Path.GetExtension(row.Path);
            if (CodeExtensions.Contains(extension))
            {
                row.Status = ManualReview;
                row.Reason = "Archivo de código o configuración de compilación; no se propone borrarlo automáticamente.";
                continue;
            }

            if (string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                row.Status = ManualReview;
                row.Reason = "Escena no detectada como dependencia de una escena habilitada; podría cargarse desde código o usarse durante pruebas.";
                continue;
            }

            if (hasDynamicAssetDatabaseLoads || hasAddressablesOrAssetBundles)
            {
                row.Status = ManualReview;
                row.Reason = "Hay mecanismos de carga por ruta/Addressables/AssetBundle en código; la referencia a este recurso no se puede descartar con seguridad.";
                continue;
            }

            row.Status = LikelyUnused;
            row.Reason = "No aparece en las dependencias de las escenas habilitadas ni en las cargas estáticas resueltas del código.";
        }

        // Scene dependency evidence was added before scanning code; the static loads add evidence too.
        string assetsReportPath = Path.Combine(projectPath, AssetsReportName);
        string foldersReportPath = Path.Combine(projectPath, FoldersReportName);
        string summaryReportPath = Path.Combine(projectPath, SummaryReportName);

        WriteAssetsReport(rows.Values, assetsReportPath);
        WriteFoldersReport(rows, foldersReportPath);
        WriteSummaryReport(
            enabledScenes,
            codeFindings,
            sceneErrors,
            hasDynamicResourcesLoads,
            hasDynamicAssetDatabaseLoads,
            hasAddressablesOrAssetBundles,
            addressablesSources,
            rows.Values,
            summaryReportPath);

        EditorUtility.ClearProgressBar();

        int inUseCount = rows.Values.Count(row => row.Status == InUse);
        int likelyUnusedCount = rows.Values.Count(row => row.Status == LikelyUnused);
        int manualCount = rows.Values.Count(row => row.Status == ManualReview);
        double likelyUnusedMb = rows.Values
            .Where(row => row.Status == LikelyUnused)
            .Sum(row => row.Size) / (1024.0 * 1024.0);

        Debug.Log(
            "Hello Grandma - análisis V2 completado.\n" +
            "En uso: " + inUseCount + "\n" +
            "Probablemente sin uso: " + likelyUnusedCount + " (" + likelyUnusedMb.ToString("F2", CultureInfo.InvariantCulture) + " MB)\n" +
            "Revisión manual: " + manualCount + "\n" +
            "Informe de recursos: " + assetsReportPath + "\n" +
            "Informe de carpetas: " + foldersReportPath + "\n" +
            "Resumen: " + summaryReportPath);

        EditorUtility.DisplayDialog(
            "Hello Grandma - Asset Audit",
            "Análisis V2 completado.\n\n" +
            "En uso: " + inUseCount + "\n" +
            "Probablemente sin uso: " + likelyUnusedCount + "\n" +
            "Revisión manual: " + manualCount + "\n\n" +
            "Se han generado tres informes en la carpeta raíz del proyecto. No se ha movido ni borrado ningún archivo.",
            "Aceptar");

        EditorUtility.RevealInFinder(assetsReportPath);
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

            if (TryReadStringLiteral(expression, out string literal))
            {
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
                    finding.ResolvedPath = matches.Count == 0
                        ? "No se encontró coincidencia en Assets/**/Resources"
                        : string.Join("; ", matches);

                    foreach (string matchedPath in matches)
                    {
                        rows[matchedPath].Evidence.Add(
                            "Carga estática Resources.Load desde " + sourcePath + " (" + literal + ")");
                    }
                }
                else
                {
                    string normalized = NormalizeAssetPath(literal);
                    string matchedPath = allAssetPaths.FirstOrDefault(path =>
                        string.Equals(NormalizeAssetPath(path), normalized, StringComparison.OrdinalIgnoreCase));

                    finding.ResolvedPath = matchedPath ?? "No se encontró coincidencia exacta en Assets";
                    if (matchedPath != null)
                    {
                        rows[matchedPath].Evidence.Add(
                            "Carga estática AssetDatabase.LoadAssetAtPath desde " + sourcePath);
                    }
                }

                findings.Add(finding);
            }
            else
            {
                hasDynamicLoads = true;
                findings.Add(new CodeLoadFinding
                {
                    SourcePath = sourcePath,
                    Expression = expression,
                    Kind = kind,
                    IsStatic = false,
                    ResolvedPath = "Carga dinámica: requiere revisión manual"
                });
            }
        }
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
        string normalizedResourcePath = NormalizeResourcePath(resourcePath);
        List<string> matches = new();

        foreach (string assetPath in allAssetPaths)
        {
            foreach (string relativePath in GetResourcesRelativePaths(assetPath))
            {
                if (string.Equals(NormalizeResourcePath(relativePath), normalizedResourcePath,
                    StringComparison.OrdinalIgnoreCase))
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
            if (!string.Equals(segments[i], "Resources", StringComparison.OrdinalIgnoreCase))
                continue;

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
        string[] segments = assetPath.Replace('\\', '/').Split('/');
        return segments.Any(segment => ProtectedFolderNames.Contains(segment));
    }

    private static void WriteAssetsReport(IEnumerable<AssetRow> assetRows, string outputPath)
    {
        StringBuilder builder = new();
        AppendCsvRow(builder, "Ruta", "Estado", "Tamaño (MB)", "Motivo", "Evidencias");

        foreach (AssetRow row in assetRows.OrderBy(row => row.Status).ThenBy(row => row.Path, StringComparer.OrdinalIgnoreCase))
        {
            string evidence = string.Join(" | ", row.Evidence.OrderBy(value => value, StringComparer.OrdinalIgnoreCase));
            AppendCsvRow(
                builder,
                row.Path,
                row.Status,
                ToMb(row.Size),
                row.Reason ?? string.Empty,
                evidence);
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
        AppendCsvRow(builder, "Carpeta", "Estado", "Total archivos", "En uso", "Probablemente sin uso", "Revisión manual", "Tamaño total (MB)");

        foreach (string folder in folders)
        {
            string prefix = folder.TrimEnd('/') + "/";
            AssetRow[] contained = rows.Values
                .Where(row => row.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (contained.Length == 0)
                continue;

            int used = contained.Count(row => row.Status == InUse);
            int unused = contained.Count(row => row.Status == LikelyUnused);
            int manual = contained.Count(row => row.Status == ManualReview);

            string status;
            if (manual > 0)
                status = ManualReview;
            else if (used == contained.Length)
                status = InUse;
            else if (used > 0)
                status = "USO PARCIAL";
            else
                status = LikelyUnused;

            AppendCsvRow(
                builder,
                folder,
                status,
                contained.Length.ToString(CultureInfo.InvariantCulture),
                used.ToString(CultureInfo.InvariantCulture),
                unused.ToString(CultureInfo.InvariantCulture),
                manual.ToString(CultureInfo.InvariantCulture),
                ToMb(contained.Sum(row => row.Size)));
        }

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(true));
    }

    private static void WriteSummaryReport(
        EditorBuildSettingsScene[] enabledScenes,
        List<CodeLoadFinding> codeFindings,
        List<string> sceneErrors,
        bool hasDynamicResourcesLoads,
        bool hasDynamicAssetDatabaseLoads,
        bool hasAddressablesOrAssetBundles,
        List<string> addressablesSources,
        IEnumerable<AssetRow> rows,
        string outputPath)
    {
        StringBuilder builder = new();
        builder.AppendLine("HELLO GRANDMA - INFORME DE ANÁLISIS DE RECURSOS V2");
        builder.AppendLine("Generado: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        builder.AppendLine();
        builder.AppendLine("IMPORTANTE: este análisis no mueve, renombra ni borra archivos.");
        builder.AppendLine("'PROBABLEMENTE SIN USO' significa que no se encontró una referencia estática desde las escenas habilitadas o las cargas estáticas reconocidas; no es una autorización automática para borrar.");
        builder.AppendLine("Al mover cualquier recurso en Unity, conserva siempre su archivo .meta para mantener el GUID.");
        builder.AppendLine();

        builder.AppendLine("ESCENAS HABILITADAS EN BUILD SETTINGS:");
        foreach (EditorBuildSettingsScene scene in enabledScenes)
            builder.AppendLine("- " + scene.path);

        if (sceneErrors.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("AVISOS AL LEER ESCENAS:");
            foreach (string error in sceneErrors)
                builder.AppendLine("- " + error);
        }

        builder.AppendLine();
        builder.AppendLine("CARGAS DINÁMICAS DETECTADAS:");
        builder.AppendLine("- Resources.Load* dinámico: " + (hasDynamicResourcesLoads ? "Sí" : "No"));
        builder.AppendLine("- AssetDatabase.LoadAssetAtPath dinámico: " + (hasDynamicAssetDatabaseLoads ? "Sí" : "No"));
        builder.AppendLine("- Referencias a Addressables/AssetBundle en código: " + (hasAddressablesOrAssetBundles ? "Sí" : "No"));

        builder.AppendLine();
        builder.AppendLine("LLAMADAS DE CARGA DETECTADAS EN C#:");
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
                if (!string.IsNullOrWhiteSpace(finding.ResolvedPath))
                    builder.AppendLine("  Resolución: " + finding.ResolvedPath);
            }
        }

        if (addressablesSources.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("ARCHIVOS CON REFERENCIAS A ADDRESSABLES/ASSETBUNDLE:");
            foreach (string source in addressablesSources)
                builder.AppendLine("- " + source);
        }

        builder.AppendLine();
        builder.AppendLine("RESUMEN DE CLASIFICACIÓN:");
        builder.AppendLine("- En uso: " + rows.Count(row => row.Status == InUse));
        builder.AppendLine("- Probablemente sin uso: " + rows.Count(row => row.Status == LikelyUnused));
        builder.AppendLine("- Revisión manual: " + rows.Count(row => row.Status == ManualReview));
        builder.AppendLine();
        builder.AppendLine("LIMITACIONES:");
        builder.AppendLine("- No ejecuta el juego ni simula todos los caminos de código.");
        builder.AppendLine("- No resuelve nombres construidos con variables, interpolación, enums o concatenaciones.");
        builder.AppendLine("- Si detecta Resources.Load* dinámico, conserva para revisión manual todos los recursos dentro de carpetas Resources.");
        builder.AppendLine("- Si detecta cargas dinámicas con AssetDatabase, Addressables o AssetBundle, clasifica conservadoramente los recursos no confirmados como revisión manual.");
        builder.AppendLine("- Los recursos incluidos en escenas de prueba, cargados por reflexión o usados por herramientas externas pueden requerir revisión manual.");
        builder.AppendLine("- Antes de borrar candidatos, revisa el resultado en Unity, haz una copia/commit y prueba MainMenu y ZoneMap.");

        File.WriteAllText(outputPath, builder.ToString(), new UTF8Encoding(true));
    }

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

    private static long GetFileSize(string assetPath)
    {
        try
        {
            string absolutePath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            return File.Exists(absolutePath) ? new FileInfo(absolutePath).Length : 0L;
        }
        catch
        {
            return 0L;
        }
    }
}
#endif
