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
/// Safe asset-usage audit for Hello Grandma.
/// Reports only: it never moves, renames, or deletes project files.
/// Install under Assets/Editor and run:
/// Tools > Hello Grandma > Analyze Asset Usage (Safe V4)
/// </summary>
public static class UnusedAssetsFinderV4
{
    private const string AssetsReportName = "UnusedAssetsReport_v4.csv";
    private const string FoldersReportName = "UnusedFoldersReport_v4.csv";
    private const string SummaryReportName = "UnusedAssetsAnalysis_v4.txt";

    private const string InUse = "EN USO";
    private const string Referenced = "REFERENCIADO (NO ALCANZABLE DESDE ESCENAS)";
    private const string NoReferences = "SIN REFERENCIAS DETECTADAS";
    private const string ManualReview = "REVISIÓN MANUAL";

    // Protect exact technical roots, not every folder that happens to share a name.
    private static readonly string[] ProtectedRoots =
    {
        "Assets/Editor/",
        "Assets/Plugins/",
        "Assets/Settings/",
        "Assets/Fonts/",
        "Assets/TextMesh Pro/",
        "Assets/StreamingAssets/",
        "Assets/Gizmos/",
        "Assets/AddressableAssetsData/"
    };

    private static readonly Regex ResourceCallRegex = new Regex(
        @"\bResources\s*\.\s*Load(?:All|Async)?\s*(?:<[^>]+>)?\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex AddressablesCallRegex = new Regex(
        @"\bAddressables\s*\.\s*(?:LoadAssetAsync|LoadAssetsAsync|LoadResourceLocationsAsync|InstantiateAsync|LoadSceneAsync|DownloadDependenciesAsync|LoadContentCatalogAsync)\b",
        RegexOptions.Compiled);

    private static readonly Regex AssetBundleRuntimeRegex = new Regex(
        @"\bAssetBundle\s*\.\s*(?:LoadFromFile|LoadFromMemory|LoadFromStream|LoadFromFileAsync|LoadFromMemoryAsync|LoadFromStreamAsync)\b",
        RegexOptions.Compiled);

    private static readonly Regex ConstStringRegex = new Regex(
        @"\bconst\s+string\s+(?<name>@?[A-Za-z_][A-Za-z0-9_]*)\s*=\s*@?""(?<value>(?:\\.|[^""\\])*)""\s*;",
        RegexOptions.Compiled);

    private sealed class AssetRow
    {
        public string Path;
        public string Status;
        public string Reason;
        public long Size;
        public bool HasAnalysisError;
        public readonly HashSet<string> Evidence = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ReferencedBy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class LoadFinding
    {
        public string SourcePath;
        public string Expression;
        public string Kind;
        public string Resolution;
        public bool IsStatic;
        public int CandidateCount;
    }

    [MenuItem("Tools/Hello Grandma/Analyze Asset Usage (Safe V4)")]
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

        HashSet<string> assetPathSet = new HashSet<string>(allAssetPaths, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, AssetRow> rows = allAssetPaths.ToDictionary(
            path => path,
            path => new AssetRow { Path = path, Size = GetFileSize(projectPath, path) },
            StringComparer.OrdinalIgnoreCase);

        EditorBuildSettingsScene[] enabledScenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled && !string.IsNullOrWhiteSpace(scene.path))
            .ToArray();

        if (enabledScenes.Length == 0)
            throw new InvalidOperationException("No hay escenas habilitadas en Build Settings. Se cancela el análisis para evitar conclusiones engañosas.");

        // A. Reverse references from every asset, including orphan prefabs and ScriptableObjects.
        for (int i = 0; i < allAssetPaths.Length; i++)
        {
            string source = allAssetPaths[i];
            ShowProgress("Indexando referencias", source, i, allAssetPaths.Length);
            try
            {
                foreach (string dependency in AssetDatabase.GetDependencies(source, false))
                {
                    if (assetPathSet.Contains(dependency) && !SamePath(source, dependency))
                        rows[dependency].ReferencedBy.Add(source);
                }
            }
            catch (Exception ex)
            {
                rows[source].HasAnalysisError = true;
                rows[source].Reason = "No se pudieron leer sus dependencias: " + ex.Message;
            }
        }

        // B. Reachability from enabled scenes. If any enabled scene fails, stop rather than trust negatives.
        HashSet<string> reachable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<string> sceneErrors = new List<string>();
        for (int i = 0; i < enabledScenes.Length; i++)
        {
            string scenePath = enabledScenes[i].path;
            ShowProgress("Analizando escenas", scenePath, i, enabledScenes.Length);
            if (!File.Exists(Path.Combine(projectPath, scenePath)))
            {
                sceneErrors.Add("No se encontró la escena habilitada: " + scenePath);
                continue;
            }

            try
            {
                foreach (string dependency in AssetDatabase.GetDependencies(scenePath, true))
                {
                    if (!assetPathSet.Contains(dependency)) continue;
                    reachable.Add(dependency);
                    rows[dependency].Evidence.Add("Dependencia de escena habilitada: " + scenePath);
                }
                if (assetPathSet.Contains(scenePath))
                {
                    reachable.Add(scenePath);
                    rows[scenePath].Evidence.Add("Escena habilitada en Build Settings");
                }
            }
            catch (Exception ex)
            {
                sceneErrors.Add("Error leyendo " + scenePath + ": " + ex.Message);
            }
        }
        if (sceneErrors.Count > 0)
            throw new InvalidOperationException("No se puede generar un informe fiable porque no se han podido analizar todas las escenas habilitadas:\n" + string.Join("\n", sceneErrors));

        // C. Only inspect runtime scripts that are themselves reachable from enabled scenes.
        // Editor scripts and previous versions of this analyzer are deliberately excluded.
        string[] activeScripts = reachable
            .Where(IsRuntimeCSharpScript)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        List<LoadFinding> findings = new List<LoadFinding>();
        HashSet<string> dynamicResourceCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> staticallyLoadedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool hasUnboundedDynamicResourceLoad = false;
        bool hasAddressablesCalls = false;
        bool hasAssetBundleRuntimeCalls = false;

        for (int i = 0; i < activeScripts.Length; i++)
        {
            string scriptPath = activeScripts[i];
            ShowProgress("Analizando cargas en scripts activos", scriptPath, i, activeScripts.Length);
            string absolute = Path.Combine(projectPath, scriptPath);
            string source;
            try { source = File.ReadAllText(absolute); }
            catch (Exception ex)
            {
                findings.Add(new LoadFinding { SourcePath = scriptPath, Kind = "LECTURA DE CÓDIGO", Expression = ex.Message, Resolution = "No se pudo leer el script." });
                continue;
            }

            string codeWithoutComments = RemoveCommentsPreservingStrings(source);
            Dictionary<string, string> constants = ReadConstStrings(codeWithoutComments);

            foreach (string expression in ExtractCallArguments(codeWithoutComments, ResourceCallRegex))
            {
                string expanded = ExpandConstIdentifiers(expression, constants);
                string literal;
                if (TryEvaluateStringExpression(expanded, out literal))
                {
                    List<string> matches = ResolveResourcesPath(literal, allAssetPaths);
                    findings.Add(new LoadFinding
                    {
                        SourcePath = scriptPath,
                        Kind = "Resources.Load",
                        Expression = expression.Trim(),
                        IsStatic = true,
                        CandidateCount = matches.Count,
                        Resolution = matches.Count == 0 ? "No se encontró el recurso en una carpeta Resources." : string.Join("; ", matches)
                    });
                    foreach (string match in matches)
                    {
                        staticallyLoadedRoots.Add(match);
                        rows[match].Evidence.Add("Carga estática Resources.Load desde " + scriptPath + " (" + literal + ")");
                    }
                }
                else
                {
                    List<string> candidates = InferDynamicResourceCandidates(expression, constants, allAssetPaths);
                    findings.Add(new LoadFinding
                    {
                        SourcePath = scriptPath,
                        Kind = "Resources.Load",
                        Expression = expression.Trim(),
                        IsStatic = false,
                        CandidateCount = candidates.Count,
                        Resolution = candidates.Count == 0
                            ? "No se pudo inferir una ruta; se requiere revisar manualmente Resources."
                            : "Candidatos posibles: " + candidates.Count
                    });

                    if (candidates.Count == 0)
                    {
                        hasUnboundedDynamicResourceLoad = true;
                    }
                    else
                    {
                        foreach (string candidate in candidates)
                        {
                            dynamicResourceCandidates.Add(candidate);
                            rows[candidate].Evidence.Add("Posible carga dinámica desde " + scriptPath + " (" + expression.Trim() + ")");
                        }
                    }
                }
            }

            if (AddressablesCallRegex.IsMatch(codeWithoutComments)) hasAddressablesCalls = true;
            if (AssetBundleRuntimeRegex.IsMatch(codeWithoutComments)) hasAssetBundleRuntimeCalls = true;
        }

        // D. Propagate static and possible dynamic Resources loads to their dependencies.
        // Static roots/dependencies are in use. Dynamic candidates/dependencies remain manual-review.
        foreach (string root in staticallyLoadedRoots.ToArray())
        {
            reachable.Add(root);
            foreach (string dependency in GetAssetDependencies(root, assetPathSet))
            {
                reachable.Add(dependency);
                rows[dependency].Evidence.Add("Dependencia de un recurso cargado estáticamente: " + root);
            }
        }

        foreach (string root in dynamicResourceCandidates.ToArray())
        {
            foreach (string dependency in GetAssetDependencies(root, assetPathSet))
            {
                dynamicResourceCandidates.Add(dependency);
                rows[dependency].Evidence.Add("Dependencia de un posible recurso cargado dinámicamente: " + root);
            }
        }

        // E. Addressables: only treat GUIDs found in the actual generated data folder as evidence.
        bool hasAddressablesData = ScanAddressablesData(projectPath, allAssetPaths, rows);

        // F. Detect actual AssetBundle assignments rather than searching for the word AssetBundle.
        List<string> bundledAssets = new List<string>();
        foreach (string assetPath in allAssetPaths)
        {
            try
            {
                AssetImporter importer = AssetImporter.GetAtPath(assetPath);
                if (importer != null && !string.IsNullOrEmpty(importer.assetBundleName))
                {
                    bundledAssets.Add(assetPath);
                    rows[assetPath].Evidence.Add("Tiene asignado un AssetBundle: " + importer.assetBundleName);
                }
            }
            catch { /* An importer failure is not proof of non-use. */ }
        }

        // G. Final classification. Confirmed reachability wins over uncertain dynamic candidates.
        foreach (AssetRow row in rows.Values)
        {
            if (reachable.Contains(row.Path) || row.Evidence.Any(e => e.StartsWith("GUID encontrado en datos de Addressables", StringComparison.Ordinal)))
            {
                row.Status = InUse;
                row.Reason = "Alcanzable desde una escena habilitada o dependencia de una carga estática/entrada de Addressables.";
                continue;
            }

            if (row.HasAnalysisError)
            {
                row.Status = ManualReview;
                if (string.IsNullOrEmpty(row.Reason)) row.Reason = "No se pudo completar el análisis de dependencias.";
                continue;
            }

            if (dynamicResourceCandidates.Contains(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = "Puede ser cargado por una llamada Resources.Load dinámica; se han acotado los candidatos por la ruta inferida.";
                continue;
            }

            if (hasUnboundedDynamicResourceLoad && IsInsideResources(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = "Existe una carga dinámica Resources.Load sin prefijo/ruta inferible; cualquier recurso de Resources podría ser candidato.";
                continue;
            }

            if (IsInsideProtectedRoot(row.Path))
            {
                row.Status = ManualReview;
                row.Reason = "Pertenece a una ubicación técnica protegida; no se propone eliminarla automáticamente.";
                continue;
            }

            string extension = Path.GetExtension(row.Path);
            if (IsCodeOrBuildConfig(extension))
            {
                row.Status = ManualReview;
                row.Reason = "Código o configuración; requiere revisión específica y no se considera un recurso eliminable.";
                continue;
            }

            if (string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                row.Status = ManualReview;
                row.Reason = "Escena no habilitada en Build Settings; puede cargarse desde código o utilizarse en pruebas.";
                continue;
            }

            if (bundledAssets.Contains(row.Path) || hasAssetBundleRuntimeCalls)
            {
                if (bundledAssets.Contains(row.Path))
                {
                    row.Status = ManualReview;
                    row.Reason = "Tiene asignación de AssetBundle; comprueba cómo se construye y carga ese bundle.";
                    continue;
                }
            }

            if (hasAddressablesData && hasAddressablesCalls)
            {
                // GUID entries are already marked InUse. Remaining assets are not globally marked manual.
                // Addressable-by-address strings that are not represented in data need project-specific review.
            }

            if (row.ReferencedBy.Count > 0)
            {
                row.Status = Referenced;
                row.Reason = "Está referenciado por otro asset, pero no se ha encontrado una ruta desde escenas habilitadas o cargas reconocidas.";
                continue;
            }

            row.Status = NoReferences;
            row.Reason = "No se han encontrado referencias entrantes ni una ruta de uso reconocida. No demuestra por sí solo que sea eliminable.";
        }

        string assetsReport = Path.Combine(projectPath, AssetsReportName);
        string foldersReport = Path.Combine(projectPath, FoldersReportName);
        string summaryReport = Path.Combine(projectPath, SummaryReportName);

        WriteAssetsReport(rows.Values, assetsReport);
        WriteFoldersReport(rows, foldersReport);
        WriteSummaryReport(enabledScenes, findings, activeScripts.Length, hasUnboundedDynamicResourceLoad,
            hasAddressablesData, hasAddressablesCalls, hasAssetBundleRuntimeCalls, bundledAssets,
            rows.Values, summaryReport);

        EditorUtility.ClearProgressBar();
        int used = rows.Values.Count(r => r.Status == InUse);
        int referenced = rows.Values.Count(r => r.Status == Referenced);
        int noReferences = rows.Values.Count(r => r.Status == NoReferences);
        int manual = rows.Values.Count(r => r.Status == ManualReview);

        Debug.Log("Hello Grandma - análisis V4 completado.\n" +
                  "En uso: " + used + "\n" +
                  "Referenciados fuera de escenas: " + referenced + "\n" +
                  "Sin referencias detectadas: " + noReferences + "\n" +
                  "Revisión manual: " + manual + "\nInforme: " + assetsReport);

        EditorUtility.DisplayDialog("Hello Grandma - Asset Audit",
            "Análisis V4 completado.\n\n" +
            "En uso: " + used + "\n" +
            "Referenciados fuera de escenas: " + referenced + "\n" +
            "Sin referencias detectadas: " + noReferences + "\n" +
            "Revisión manual: " + manual + "\n\n" +
            "Se han generado tres informes en la raíz del proyecto. No se ha movido ni borrado ningún archivo.", "Aceptar");
        EditorUtility.RevealInFinder(assetsReport);
    }

    private static bool IsRuntimeCSharpScript(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".cs", StringComparison.OrdinalIgnoreCase)) return false;
        string normalized = NormalizePath(path);
        if (normalized.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        string file = Path.GetFileName(normalized);
        if (file.StartsWith("UnusedAssetsFinder", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static bool IsCodeOrBuildConfig(string extension)
    {
        return extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".asmdef", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".asmref", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".rsp", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInsideProtectedRoot(string path)
    {
        string normalized = NormalizePath(path);
        return ProtectedRoots.Any(root => normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsInsideResources(string path)
    {
        string[] parts = NormalizePath(path).Split('/');
        return parts.Take(parts.Length - 1).Any(part => string.Equals(part, "Resources", StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> GetAssetDependencies(string assetPath, HashSet<string> allPaths)
    {
        List<string> result = new List<string>();
        try
        {
            foreach (string dependency in AssetDatabase.GetDependencies(assetPath, true))
                if (allPaths.Contains(dependency) && !SamePath(assetPath, dependency)) result.Add(dependency);
        }
        catch { /* The caller keeps the root classified; dependency uncertainty is documented. */ }
        return result;
    }

    private static Dictionary<string, string> ReadConstStrings(string source)
    {
        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in ConstStringRegex.Matches(source))
        {
            string name = match.Groups["name"].Value.TrimStart('@');
            string value = UnescapeString(match.Groups["value"].Value);
            values[name] = value;
        }
        return values;
    }

    private static string ExpandConstIdentifiers(string expression, Dictionary<string, string> constants)
    {
        string result = expression;
        foreach (KeyValuePair<string, string> pair in constants.OrderByDescending(p => p.Key.Length))
        {
            result = Regex.Replace(result, @"(?<![A-Za-z0-9_])" + Regex.Escape(pair.Key) + @"(?![A-Za-z0-9_])",
                "\"" + EscapeForCSharpString(pair.Value) + "\"");
        }
        return result;
    }

    private static bool TryEvaluateStringExpression(string expression, out string value)
    {
        value = null;
        string text = expression.Trim();
        if (text.StartsWith("$", StringComparison.Ordinal)) return false;
        if (text.StartsWith("@\"", StringComparison.Ordinal)) text = text.Substring(1);
        if (text.Length < 2 || text[0] != '"') return false;

        StringBuilder combined = new StringBuilder();
        int index = 0;
        while (index < text.Length)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            if (index >= text.Length || text[index] != '"') return false;
            index++;
            StringBuilder segment = new StringBuilder();
            bool closed = false;
            while (index < text.Length)
            {
                char c = text[index++];
                if (c == '\\' && index < text.Length)
                {
                    char next = text[index++];
                    segment.Append(next == 'n' ? '\n' : next == 'r' ? '\r' : next == 't' ? '\t' : next);
                }
                else if (c == '"') { closed = true; break; }
                else segment.Append(c);
            }
            if (!closed) return false;
            combined.Append(segment);
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            if (index == text.Length) { value = combined.ToString(); return true; }
            if (text[index] != '+') return false;
            index++;
        }
        return false;
    }

    private static List<string> InferDynamicResourceCandidates(string expression, Dictionary<string, string> constants, string[] allAssetPaths)
    {
        // Build a conservative folder prefix from literal text and known const-string values.
        // Example: $"{basePath}{itemType}" can be scoped when basePath is a const string.
        List<string> fragments = ExtractStringFragments(expression);
        foreach (KeyValuePair<string, string> pair in constants)
        {
            if (Regex.IsMatch(expression, @"(?<![A-Za-z0-9_])" + Regex.Escape(pair.Key) + @"(?![A-Za-z0-9_])"))
                fragments.Add(pair.Value);
        }

        string prefix = string.Empty;
        foreach (string fragment in fragments)
        {
            string candidate = NormalizePath(fragment).Trim().TrimStart('/');
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            bool endsWithSeparator = candidate.EndsWith("/", StringComparison.Ordinal);
            string withoutExtension = candidate;
            if (!endsWithSeparator)
            {
                string extension = Path.GetExtension(withoutExtension);
                if (!string.IsNullOrEmpty(extension)) withoutExtension = withoutExtension.Substring(0, withoutExtension.Length - extension.Length);
            }
            string inferred = endsWithSeparator ? withoutExtension :
                (withoutExtension.LastIndexOf('/') >= 0 ? withoutExtension.Substring(0, withoutExtension.LastIndexOf('/') + 1) : string.Empty);
            if (inferred.Length > prefix.Length) prefix = inferred;
        }

        List<string> candidates = new List<string>();
        foreach (string assetPath in allAssetPaths)
        {
            foreach (string resourceRelative in GetResourcesRelativePaths(assetPath))
            {
                string normalized = NormalizePath(resourceRelative).TrimStart('/');
                string comparable = normalized;
                string extension = Path.GetExtension(comparable);
                if (!string.IsNullOrEmpty(extension)) comparable = comparable.Substring(0, comparable.Length - extension.Length);
                if (prefix.Length == 0 || comparable.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(assetPath);
                    break;
                }
            }
        }
        return candidates;
    }

    private static List<string> ExtractStringFragments(string expression)
    {
        List<string> fragments = new List<string>();
        MatchCollection matches = Regex.Matches(expression, "@?\\\"(?<v>(?:\\\\.|[^\"\\\\])*)\\\"");
        foreach (Match match in matches) fragments.Add(UnescapeString(match.Groups["v"].Value));

        // Interpolated strings contain literal text outside {expressions}; extract those portions too.
        foreach (Match match in Regex.Matches(expression, @"\$""(?<v>[^""]*)"""))
        {
            string raw = match.Groups["v"].Value;
            string literalOnly = Regex.Replace(raw, @"\{[^}]*\}", "");
            if (!string.IsNullOrWhiteSpace(literalOnly)) fragments.Add(literalOnly);
        }
        return fragments;
    }

    private static List<string> ResolveResourcesPath(string resourcePath, string[] allAssetPaths)
    {
        string normalized = NormalizeResourcePath(resourcePath);
        List<string> matches = new List<string>();
        foreach (string assetPath in allAssetPaths)
        {
            foreach (string relative in GetResourcesRelativePaths(assetPath))
            {
                if (string.Equals(NormalizeResourcePath(relative), normalized, StringComparison.OrdinalIgnoreCase))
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
        string[] segments = NormalizePath(assetPath).Split('/');
        for (int i = 0; i < segments.Length - 1; i++)
            if (string.Equals(segments[i], "Resources", StringComparison.OrdinalIgnoreCase))
                yield return string.Join("/", segments.Skip(i + 1));
    }

    private static IEnumerable<string> ExtractCallArguments(string source, Regex callRegex)
    {
        foreach (Match match in callRegex.Matches(source))
        {
            int open = match.Index + match.Length - 1;
            string argument = ReadFirstArgument(source, open);
            if (argument != null) yield return argument;
        }
    }

    private static string ReadFirstArgument(string source, int openParen)
    {
        int depth = 0;
        bool inString = false;
        bool verbatim = false;
        bool escaped = false;
        int start = openParen + 1;
        for (int i = openParen + 1; i < source.Length; i++)
        {
            char c = source[i];
            if (inString)
            {
                if (verbatim)
                {
                    if (c == '"' && i + 1 < source.Length && source[i + 1] == '"') { i++; continue; }
                    if (c == '"') inString = false;
                }
                else
                {
                    if (escaped) { escaped = false; continue; }
                    if (c == '\\') { escaped = true; continue; }
                    if (c == '"') inString = false;
                }
                continue;
            }
            if (c == '@' && i + 1 < source.Length && source[i + 1] == '"') { inString = true; verbatim = true; i++; continue; }
            if (c == '"') { inString = true; verbatim = false; continue; }
            if (c == '(' || c == '[' || c == '{') depth++;
            else if (c == ')' || c == ']' || c == '}')
            {
                if (c == ')' && depth == 0) return source.Substring(start, i - start).Trim();
                depth--;
            }
            else if (c == ',' && depth == 0) return source.Substring(start, i - start).Trim();
        }
        return null;
    }

    private static string RemoveCommentsPreservingStrings(string source)
    {
        StringBuilder result = new StringBuilder(source.Length);
        bool inString = false, verbatim = false, escaped = false, lineComment = false, blockComment = false;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            char next = i + 1 < source.Length ? source[i + 1] : '\0';
            if (lineComment)
            {
                if (c == '\n') { lineComment = false; result.Append(c); }
                else result.Append(' ');
                continue;
            }
            if (blockComment)
            {
                if (c == '*' && next == '/') { result.Append("  "); i++; blockComment = false; }
                else result.Append(c == '\n' ? '\n' : ' ');
                continue;
            }
            if (inString)
            {
                result.Append(c);
                if (verbatim)
                {
                    if (c == '"' && next == '"') { result.Append(next); i++; continue; }
                    if (c == '"') inString = false;
                }
                else
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                }
                continue;
            }
            if (c == '/' && next == '/') { result.Append("  "); i++; lineComment = true; continue; }
            if (c == '/' && next == '*') { result.Append("  "); i++; blockComment = true; continue; }
            if (c == '@' && next == '"') { result.Append("@\""); i++; inString = true; verbatim = true; continue; }
            if (c == '"') { result.Append(c); inString = true; verbatim = false; continue; }
            result.Append(c);
        }
        return result.ToString();
    }

    private static bool ScanAddressablesData(string projectPath, string[] assetPaths, Dictionary<string, AssetRow> rows)
    {
        const string folder = "Assets/AddressableAssetsData";
        if (!AssetDatabase.IsValidFolder(folder)) return false;

        Dictionary<string, string> guidToPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string assetPath in assetPaths)
        {
            string meta = Path.Combine(projectPath, assetPath + ".meta");
            if (!File.Exists(meta)) continue;
            try
            {
                Match guid = Regex.Match(File.ReadAllText(meta), @"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$");
                if (guid.Success) guidToPath[guid.Groups[1].Value] = assetPath;
            }
            catch { rows[assetPath].HasAnalysisError = true; }
        }

        string absoluteFolder = Path.Combine(projectPath, folder);
        if (!Directory.Exists(absoluteFolder)) return true;
        foreach (string file in Directory.GetFiles(absoluteFolder, "*.*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
            string content;
            try { content = File.ReadAllText(file); }
            catch { continue; }
            foreach (Match match in Regex.Matches(content, @"\b[0-9a-fA-F]{32}\b"))
            {
                string assetPath;
                if (guidToPath.TryGetValue(match.Value, out assetPath))
                    rows[assetPath].Evidence.Add("GUID encontrado en datos de Addressables: " + MakeProjectRelative(projectPath, file));
            }
        }
        return true;
    }

    private static void WriteAssetsReport(IEnumerable<AssetRow> assets, string outputPath)
    {
        StringBuilder csv = new StringBuilder();
        AppendCsvRow(csv, "Ruta", "Estado", "Tamaño (MB)", "Motivo", "Referenciado por", "Evidencias");
        foreach (AssetRow row in assets.OrderBy(r => r.Status).ThenBy(r => r.Path, StringComparer.OrdinalIgnoreCase))
            AppendCsvRow(csv, row.Path, row.Status, ToMb(row.Size), row.Reason,
                string.Join(" | ", row.ReferencedBy.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)),
                string.Join(" | ", row.Evidence.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)));
        File.WriteAllText(outputPath, csv.ToString(), new UTF8Encoding(true));
    }

    private static void WriteFoldersReport(Dictionary<string, AssetRow> rows, string outputPath)
    {
        string[] folders = AssetDatabase.GetAllAssetPaths()
            .Where(AssetDatabase.IsValidFolder)
            .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        StringBuilder csv = new StringBuilder();
        AppendCsvRow(csv, "Carpeta", "Estado", "Total archivos", "En uso", "Referenciados fuera de escenas", "Sin referencias detectadas", "Revisión manual", "Tamaño total (MB)");

        foreach (string folder in folders)
        {
            string prefix = folder.TrimEnd('/') + "/";
            AssetRow[] contained = rows.Values.Where(r => r.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (contained.Length == 0) continue;
            int used = contained.Count(r => r.Status == InUse);
            int referenced = contained.Count(r => r.Status == Referenced);
            int noRefs = contained.Count(r => r.Status == NoReferences);
            int manual = contained.Count(r => r.Status == ManualReview);
            string status = manual > 0 ? ManualReview :
                used == contained.Length ? InUse :
                noRefs == contained.Length ? NoReferences : "CONTENIDO MIXTO";
            AppendCsvRow(csv, folder, status, contained.Length.ToString(CultureInfo.InvariantCulture),
                used.ToString(CultureInfo.InvariantCulture), referenced.ToString(CultureInfo.InvariantCulture),
                noRefs.ToString(CultureInfo.InvariantCulture), manual.ToString(CultureInfo.InvariantCulture),
                ToMb(contained.Sum(r => r.Size)));
        }
        File.WriteAllText(outputPath, csv.ToString(), new UTF8Encoding(true));
    }

    private static void WriteSummaryReport(EditorBuildSettingsScene[] scenes, List<LoadFinding> findings,
        int activeScriptCount, bool unboundedDynamicResources, bool hasAddressablesData,
        bool hasAddressablesCalls, bool hasAssetBundleCalls, List<string> bundledAssets,
        IEnumerable<AssetRow> assets, string outputPath)
    {
        AssetRow[] rows = assets.ToArray();
        StringBuilder report = new StringBuilder();
        report.AppendLine("HELLO GRANDMA - INFORME DE ANÁLISIS DE RECURSOS V4");
        report.AppendLine("Generado: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        report.AppendLine();
        report.AppendLine("SEGURIDAD:");
        report.AppendLine("- Este análisis solo genera informes; no mueve, renombra ni borra archivos.");
        report.AppendLine("- 'SIN REFERENCIAS DETECTADAS' no demuestra que un archivo sea innecesario.");
        report.AppendLine("- Conserva los archivos .meta al mover recursos dentro de Unity.");
        report.AppendLine();
        report.AppendLine("ESCENAS HABILITADAS:");
        foreach (EditorBuildSettingsScene scene in scenes) report.AppendLine("- " + scene.path);
        report.AppendLine();
        report.AppendLine("ALCANCE DEL ANÁLISIS DE CÓDIGO:");
        report.AppendLine("- Scripts C# alcanzables desde las escenas habilitadas: " + activeScriptCount);
        report.AppendLine("- Se excluyen scripts bajo carpetas Editor y los analizadores UnusedAssetsFinder.");
        report.AppendLine("- Las llamadas AssetDatabase.LoadAssetAtPath no se consideran carga de runtime.");
        report.AppendLine("- AssetBundle solo se señala si se detectan llamadas runtime de carga o assets con bundle asignado; no se busca la palabra aislada.");
        report.AppendLine("- Addressables se inspecciona mediante GUIDs en Assets/AddressableAssetsData, si existe.");
        report.AppendLine();
        report.AppendLine("MECANISMOS DETECTADOS:");
        report.AppendLine("- Carga dinámica Resources.Load sin ruta inferible: " + YesNo(unboundedDynamicResources));
        report.AppendLine("- Carpeta de datos Addressables: " + YesNo(hasAddressablesData));
        report.AppendLine("- Llamadas Addressables en scripts activos: " + YesNo(hasAddressablesCalls));
        report.AppendLine("- Llamadas runtime AssetBundle en scripts activos: " + YesNo(hasAssetBundleCalls));
        report.AppendLine("- Assets con AssetBundle asignado: " + bundledAssets.Count);
        report.AppendLine();
        report.AppendLine("CARGAS RESOURCES DETECTADAS:");
        if (findings.Count == 0) report.AppendLine("- No se detectaron llamadas Resources.Load* en scripts activos.");
        foreach (LoadFinding finding in findings)
        {
            report.AppendLine("- [" + finding.Kind + "] " + finding.SourcePath);
            report.AppendLine("  Expresión: " + finding.Expression);
            report.AppendLine("  Tipo: " + (finding.IsStatic ? "Estática" : "Dinámica / candidatos acotados"));
            report.AppendLine("  Resultado: " + finding.Resolution);
        }
        report.AppendLine();
        report.AppendLine("RESUMEN:");
        report.AppendLine("- En uso: " + rows.Count(r => r.Status == InUse));
        report.AppendLine("- Referenciados fuera de escenas: " + rows.Count(r => r.Status == Referenced));
        report.AppendLine("- Sin referencias detectadas: " + rows.Count(r => r.Status == NoReferences));
        report.AppendLine("- Revisión manual: " + rows.Count(r => r.Status == ManualReview));
        report.AppendLine();
        report.AppendLine("LIMITACIONES:");
        report.AppendLine("- El análisis estático no ejecuta el juego ni simula todos los caminos.");
        report.AppendLine("- Solo se inspeccionan llamadas Resources.Load en scripts C# alcanzables desde las escenas habilitadas.");
        report.AppendLine("- Las cargas construidas con variables no constantes se acotan usando fragmentos literales; si no hay una ruta inferible, se marca Resources para revisión manual.");
        report.AppendLine("- La inferencia dinámica es conservadora y puede incluir candidatos que nunca se carguen.");
        report.AppendLine("- Reflection, nombres construidos desde datos externos, plugins nativos, escenas de pruebas no habilitadas y código generado pueden quedar fuera del análisis.");
        report.AppendLine("- Las entradas Addressables se detectan por GUID en los archivos de datos; cargas por address/key y catálogos externos requieren comprobación adicional.");
        report.AppendLine("- Los assets asignados a AssetBundle se marcan para revisión, pero no se simula la construcción ni la carga del bundle.");
        report.AppendLine("- Antes de borrar candidatos, crea un commit/copia y prueba el juego y la build.");
        File.WriteAllText(outputPath, report.ToString(), new UTF8Encoding(true));
    }

    private static string NormalizeResourcePath(string path)
    {
        string normalized = NormalizePath(path).TrimStart('/');
        string extension = Path.GetExtension(normalized);
        if (!string.IsNullOrEmpty(extension)) normalized = normalized.Substring(0, normalized.Length - extension.Length);
        return normalized.TrimEnd('/');
    }

    private static string NormalizePath(string path) { return (path ?? string.Empty).Replace('\\', '/'); }
    private static bool SamePath(string a, string b) { return string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase); }
    private static string MakeProjectRelative(string projectPath, string absolutePath)
    {
        string root = NormalizePath(projectPath).TrimEnd('/') + "/";
        string full = NormalizePath(absolutePath);
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length) : full;
    }
    private static string UnescapeString(string value)
    {
        return value.Replace("\\\"", "\"").Replace("\\\\", "\\").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\t", "\t");
    }
    private static string EscapeForCSharpString(string value) { return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\""); }
    private static string YesNo(bool value) { return value ? "Sí" : "No"; }
    private static string ToMb(long bytes) { return (bytes / (1024.0 * 1024.0)).ToString("F3", CultureInfo.InvariantCulture); }
    private static long GetFileSize(string projectPath, string assetPath)
    {
        try
        {
            string absolute = Path.Combine(projectPath, assetPath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(absolute) ? new FileInfo(absolute).Length : 0L;
        }
        catch { return 0L; }
    }
    private static void ShowProgress(string title, string detail, int index, int total)
    {
        if (EditorUtility.DisplayCancelableProgressBar("Hello Grandma - Asset Audit", title + ": " + detail,
                (float)index / Math.Max(1, total)))
            throw new OperationCanceledException();
    }
    private static void AppendCsvRow(StringBuilder builder, params string[] values)
    {
        builder.AppendLine(string.Join(",", values.Select(CsvEscape)));
    }
    private static string CsvEscape(string value)
    {
        return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
    }
}
#endif
