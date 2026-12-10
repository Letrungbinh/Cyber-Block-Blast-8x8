#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CyberBlockBlast.Editor
{
    /// <summary>
    /// One-click Unity 6 WebGL optimization, release build, and native .ZIP packager for Cyber Block Blast 8x8.
    /// Applies official Unity Web optimization recommendations (Brotli/Gzip, High managed stripping,
    /// Strip Engine Code, IL2CPP OptimizeSize, Wasm 2023, DiskSizeLTO, Geometric memory growth,
    /// Data Caching, and custom CyberArcade responsive template), persists to disk, reads back all values,
    /// generates Cloudflare Pages (_headers) & Vercel (vercel.json), and zips directly inside Unity Editor.
    /// </summary>
    public static class CyberWebGLReleaseBuilder
    {
        private const string MainScenePath = "Assets/_Project/Scenes/MainGame.unity";
        private const string CustomTemplateName = "PROJECT:CyberArcade";
        private const string BrotliBuildRelativePath = "Builds/WebGL";
        private const string ItchBuildRelativePath = "Builds/WebGL_ItchIO";
        private const string BrotliZipFileName = "CyberBlockBlast8x8_WebGL.zip";
        private const string ItchZipFileName = "CyberBlockBlast8x8_ItchIO.zip";
        private const string SourceZipFileName = "CyberBlockBlast8x8_SourceCode.zip";

        [MenuItem("Cyber Block Blast/WebGL/1. Optimize Settings (Brotli — Localhost & Cloudflare)", priority = 40)]
        public static void OptimizeForBrotliHosting()
        {
            ApplyReleaseSettings(WebGLCompressionFormat.Brotli, enableDecompressionFallback: false, presetLabel: "Brotli (Localhost / Cloudflare Pages)");
        }

        [MenuItem("Cyber Block Blast/WebGL/2. Optimize Settings (Gzip + Fallback — itch.io)", priority = 41)]
        public static void OptimizeForItchIO()
        {
            ApplyReleaseSettings(WebGLCompressionFormat.Gzip, enableDecompressionFallback: true, presetLabel: "Gzip + Decompression Fallback (itch.io)");
        }

        [MenuItem("Cyber Block Blast/WebGL/3. Build WebGL + ZIP -> Builds/WebGL (Localhost & Cloudflare)", priority = 50)]
        public static void BuildBrotliRelease()
        {
            ApplyReleaseSettings(WebGLCompressionFormat.Brotli, enableDecompressionFallback: false, presetLabel: "Brotli (Localhost / Cloudflare Pages)");
            BuildWebGLToFolder(BrotliBuildRelativePath, BrotliZipFileName, WebGLCompressionFormat.Brotli, decompressionFallback: false);
        }

        [MenuItem("Cyber Block Blast/WebGL/4. Build WebGL + ZIP -> Builds/WebGL_ItchIO (itch.io Ready)", priority = 51)]
        public static void BuildItchIORelease()
        {
            ApplyReleaseSettings(WebGLCompressionFormat.Gzip, enableDecompressionFallback: true, presetLabel: "Gzip + Decompression Fallback (itch.io)");
            BuildWebGLToFolder(ItchBuildRelativePath, ItchZipFileName, WebGLCompressionFormat.Gzip, decompressionFallback: true);
        }

        [MenuItem("Cyber Block Blast/WebGL/5. Audit Current WebGL Settings", priority = 60)]
        public static void AuditCurrentSettings()
        {
            LogReadBackReport("Current WebGL Settings Audit");
        }

        [MenuItem("Cyber Block Blast/WebGL/6. Nén bản Build WebGL hiện có thành file .ZIP", priority = 61)]
        public static void ZipExistingWebGLBuildMenu()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string itchDir = Path.Combine(projectRoot, ItchBuildRelativePath);
            string brotliDir = Path.Combine(projectRoot, BrotliBuildRelativePath);

            string sourceDir;
            string zipName;

            if (File.Exists(Path.Combine(itchDir, "index.html")))
            {
                sourceDir = itchDir;
                zipName = ItchZipFileName;
            }
            else if (File.Exists(Path.Combine(brotliDir, "index.html")))
            {
                sourceDir = brotliDir;
                zipName = BrotliZipFileName;
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "Chưa có bản Build WebGL",
                    "Chưa tìm thấy thư mục Builds/WebGL hoặc Builds/WebGL_ItchIO.\n\nHãy chọn menu '3. Build WebGL + ZIP' hoặc '4. Build WebGL + ZIP (itch.io Ready)' trước!",
                    "Đã hiểu");
                return;
            }

            string zipPath = Path.Combine(projectRoot, "Builds", zipName);
            CreateCleanZipFromDirectory(sourceDir, zipPath);
            ShowZipCompleteDialog("Đã nén WebGL .ZIP thành công!", zipPath);
        }

        [MenuItem("Cyber Block Blast/WebGL/7. Nén Source Code Unity Project thành file .ZIP (Gửi bài / Backup)", priority = 62)]
        public static void ZipCleanUnitySourceProjectMenu()
        {
            AssetDatabase.SaveAssets();

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string buildsDir = Path.Combine(projectRoot, "Builds");
            Directory.CreateDirectory(buildsDir);
            string zipPath = Path.Combine(buildsDir, SourceZipFileName);

            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            string[] includedFolders = { "Assets", "Packages", "ProjectSettings" };
            int fileCount = 0;

            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (string folder in includedFolders)
                {
                    string absFolder = Path.Combine(projectRoot, folder);
                    if (!Directory.Exists(absFolder))
                    {
                        continue;
                    }

                    foreach (string file in Directory.GetFiles(absFolder, "*", SearchOption.AllDirectories))
                    {
                        string rel = GetUnixRelativePath(projectRoot, file);
                        archive.CreateEntryFromFile(file, rel, System.IO.Compression.CompressionLevel.Optimal);
                        fileCount++;
                    }
                }

                // Include helpful root documentation and launcher scripts without touching Library/Temp/Logs/Builds.
                foreach (string rootFile in Directory.GetFiles(projectRoot, "*", SearchOption.TopDirectoryOnly))
                {
                    string ext = Path.GetExtension(rootFile).ToLowerInvariant();
                    if (ext == ".md" || ext == ".bat" || ext == ".ps1" || ext == ".txt")
                    {
                        string rel = Path.GetFileName(rootFile);
                        archive.CreateEntryFromFile(rootFile, rel, System.IO.Compression.CompressionLevel.Optimal);
                        fileCount++;
                    }
                }
            }

            float sizeMb = new FileInfo(zipPath).Length / (1024f * 1024f);
            Debug.Log($"[CyberWebGL] Đã nén {fileCount} tệp Source Code Unity ({sizeMb:F2} MB) -> {zipPath}");
            ShowZipCompleteDialog($"Đã nén {fileCount} tệp Source Code Unity!", zipPath);
        }

        private static void ApplyReleaseSettings(
            WebGLCompressionFormat compressionFormat,
            bool enableDecompressionFallback,
            string presetLabel)
        {
            NamedBuildTarget target = NamedBuildTarget.WebGL;

            PlayerSettings.productName = "Cyber Block Blast 8x8";
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);

            // WebGL Publishing & Memory settings (keeps ExplicitlyThrownExceptionsOnly for JsonUtility/network try-catch,
            // made compact & fast by Wasm 2023 native exception handling).
            PlayerSettings.WebGL.compressionFormat = compressionFormat;
            PlayerSettings.WebGL.decompressionFallback = enableDecompressionFallback;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.WebGL.initialMemorySize = 32;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;

            // Select our custom Synthwave CyberArcade template if present in Assets/WebGLTemplates/CyberArcade.
            if (Directory.Exists(Path.Combine(Application.dataPath, "WebGLTemplates", "CyberArcade")))
            {
                PlayerSettings.WebGL.template = CustomTemplateName;
            }

            // Per-machine Wasm optimization (stored in Library/EditorUserBuildSettings.asset).
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;

            // Persist PlayerSettings to ProjectSettings/ProjectSettings.asset immediately.
            AssetDatabase.SaveAssets();

            LogReadBackReport($"Applied & Saved WebGL Preset: {presetLabel}");
        }

        private static void BuildWebGLToFolder(
            string relativeOutputFolder,
            string zipFileName,
            WebGLCompressionFormat compression,
            bool decompressionFallback)
        {
            if (!File.Exists(MainScenePath))
            {
                Debug.LogError($"[CyberWebGL] Main scene not found at '{MainScenePath}'. Run Quick Setup first.");
                return;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                Debug.Log("[CyberWebGL] Switching active build target to WebGL...");
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
                if (!switched)
                {
                    Debug.LogError("[CyberWebGL] Failed to switch build target to WebGL. Verify WebGL Build Support is installed.");
                    return;
                }
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputPath = Path.Combine(projectRoot, relativeOutputFolder);
            Directory.CreateDirectory(outputPath);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            Debug.Log($"[CyberWebGL] Starting WebGL release build to '{outputPath}'...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[CyberWebGL] WebGL Build FAILED: {summary.result} ({summary.totalErrors} errors).");
                return;
            }

            // Generate Cloudflare Pages / Netlify `_headers` and Vercel `vercel.json` when using pre-compressed files without fallback.
            if (!decompressionFallback && compression != WebGLCompressionFormat.Disabled)
            {
                WriteCloudflareHeadersFile(outputPath, compression);
                WriteVercelConfigFile(outputPath, compression);
            }

            // Automatically package a clean cross-platform .ZIP (forward slashes, index.html at root) right inside Unity!
            string zipPath = Path.Combine(projectRoot, "Builds", zipFileName);
            CreateCleanZipFromDirectory(outputPath, zipPath);

            LogBuildOutputSizes(outputPath, zipPath, summary);
            ShowZipCompleteDialog("Build WebGL & Đóng gói .ZIP thành công!", zipPath);
        }

        private static void CreateCleanZipFromDirectory(string sourceDirectory, string destinationZipPath)
        {
            string parentDir = Path.GetDirectoryName(destinationZipPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            if (File.Exists(destinationZipPath))
            {
                File.Delete(destinationZipPath);
            }

            using (var archive = ZipFile.Open(destinationZipPath, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories))
                {
                    // Use forward slashes inside the ZIP so itch.io / Cloudflare Linux servers extract cleanly.
                    string entryName = GetUnixRelativePath(sourceDirectory, file);
                    archive.CreateEntryFromFile(file, entryName, System.IO.Compression.CompressionLevel.Optimal);
                }
            }
        }

        private static string GetUnixRelativePath(string rootDirectory, string fullFilePath)
        {
            string root = Path.GetFullPath(rootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(fullFilePath);

            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return full.Substring(root.Length).Replace('\\', '/');
            }

            return Path.GetFileName(full);
        }

        private static void ShowZipCompleteDialog(string title, string zipPath)
        {
            float sizeMb = File.Exists(zipPath) ? new FileInfo(zipPath).Length / (1024f * 1024f) : 0f;
            Debug.Log($"[CyberWebGL] ZIP Ready ({sizeMb:F2} MB): {zipPath}");
            EditorUtility.RevealInFinder(zipPath);
            EditorUtility.DisplayDialog(
                title,
                $"File .ZIP đã sẵn sàng ({sizeMb:F2} MB):\n{zipPath}\n\nThư mục chứa file .ZIP vừa được tự động mở cho bạn!",
                "OK");
        }

        private static void WriteCloudflareHeadersFile(string buildOutputDir, WebGLCompressionFormat compression)
        {
            string ext = compression == WebGLCompressionFormat.Brotli ? "br" : "gz";
            string encoding = compression == WebGLCompressionFormat.Brotli ? "br" : "gzip";

            var sb = new StringBuilder();
            sb.AppendLine("# Cloudflare Pages / Netlify headers for Unity 6 WebGL pre-compressed assets");
            sb.AppendLine("# Note: *.loader.js stays uncompressed (do NOT apply Content-Encoding to /Build/* blindly).");
            sb.AppendLine();
            sb.AppendLine($"/Build/*.wasm.{ext}");
            sb.AppendLine("  Content-Type: application/wasm");
            sb.AppendLine($"  Content-Encoding: {encoding}");
            sb.AppendLine("  Cache-Control: public, max-age=31536000, immutable");
            sb.AppendLine();
            sb.AppendLine($"/Build/*.js.{ext}");
            sb.AppendLine("  Content-Type: application/javascript");
            sb.AppendLine($"  Content-Encoding: {encoding}");
            sb.AppendLine("  Cache-Control: public, max-age=31536000, immutable");
            sb.AppendLine();
            sb.AppendLine($"/Build/*.data.{ext}");
            sb.AppendLine("  Content-Type: application/octet-stream");
            sb.AppendLine($"  Content-Encoding: {encoding}");
            sb.AppendLine("  Cache-Control: public, max-age=31536000, immutable");
            sb.AppendLine();
            sb.AppendLine($"/Build/*.symbols.json.{ext}");
            sb.AppendLine("  Content-Type: application/json");
            sb.AppendLine($"  Content-Encoding: {encoding}");

            File.WriteAllText(Path.Combine(buildOutputDir, "_headers"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void WriteVercelConfigFile(string buildOutputDir, WebGLCompressionFormat compression)
        {
            string ext = compression == WebGLCompressionFormat.Brotli ? "br" : "gz";
            string encoding = compression == WebGLCompressionFormat.Brotli ? "br" : "gzip";

            string json = "{\n"
                + "  \"headers\": [\n"
                + "    {\n"
                + $"      \"source\": \"/Build/(.*).wasm.{ext}\",\n"
                + "      \"headers\": [\n"
                + "        { \"key\": \"Content-Type\", \"value\": \"application/wasm\" },\n"
                + $"        {{ \"key\": \"Content-Encoding\", \"value\": \"{encoding}\" }}\n"
                + "      ]\n"
                + "    },\n"
                + "    {\n"
                + $"      \"source\": \"/Build/(.*).js.{ext}\",\n"
                + "      \"headers\": [\n"
                + "        { \"key\": \"Content-Type\", \"value\": \"application/javascript\" },\n"
                + $"        {{ \"key\": \"Content-Encoding\", \"value\": \"{encoding}\" }}\n"
                + "      ]\n"
                + "    },\n"
                + "    {\n"
                + $"      \"source\": \"/Build/(.*).data.{ext}\",\n"
                + "      \"headers\": [\n"
                + "        { \"key\": \"Content-Type\", \"value\": \"application/octet-stream\" },\n"
                + $"        {{ \"key\": \"Content-Encoding\", \"value\": \"{encoding}\" }}\n"
                + "      ]\n"
                + "    }\n"
                + "  ]\n"
                + "}\n";

            File.WriteAllText(Path.Combine(buildOutputDir, "vercel.json"), json, new UTF8Encoding(false));
        }

        private static void LogReadBackReport(string header)
        {
            NamedBuildTarget target = NamedBuildTarget.WebGL;
            var sb = new StringBuilder();
            sb.AppendLine($"[CyberWebGL] {header}:");
            sb.AppendLine($"  activeBuildTarget         = {EditorUserBuildSettings.activeBuildTarget}");
            sb.AppendLine($"  template                  = {PlayerSettings.WebGL.template}");
            sb.AppendLine($"  compressionFormat         = {PlayerSettings.WebGL.compressionFormat}");
            sb.AppendLine($"  decompressionFallback     = {PlayerSettings.WebGL.decompressionFallback}");
            sb.AppendLine($"  stripEngineCode           = {PlayerSettings.stripEngineCode}");
            sb.AppendLine($"  stripUnusedMeshComponents = {PlayerSettings.stripUnusedMeshComponents}");
            sb.AppendLine($"  managedStrippingLevel     = {PlayerSettings.GetManagedStrippingLevel(target)}");
            sb.AppendLine($"  il2cppCodeGeneration      = {PlayerSettings.GetIl2CppCodeGeneration(target)}");
            sb.AppendLine($"  apiCompatibilityLevel     = {PlayerSettings.GetApiCompatibilityLevel(target)}");
            sb.AppendLine($"  exceptionSupport          = {PlayerSettings.WebGL.exceptionSupport}");
            sb.AppendLine($"  debugSymbolMode           = {PlayerSettings.WebGL.debugSymbolMode}");
            sb.AppendLine($"  dataCaching               = {PlayerSettings.WebGL.dataCaching}");
            sb.AppendLine($"  wasm2023                  = {PlayerSettings.WebGL.wasm2023}");
            sb.AppendLine($"  initialMemorySize         = {PlayerSettings.WebGL.initialMemorySize} MB");
            sb.AppendLine($"  maximumMemorySize         = {PlayerSettings.WebGL.maximumMemorySize} MB");
            sb.AppendLine($"  memoryGrowthMode          = {PlayerSettings.WebGL.memoryGrowthMode}");
            sb.AppendLine($"  codeOptimization (local)  = {UnityEditor.WebGL.UserBuildSettings.codeOptimization}");
            Debug.Log(sb.ToString());
        }

        private static void LogBuildOutputSizes(string outputPath, string zipPath, BuildSummary summary)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[CyberWebGL] BUILD SUCCEEDED in {summary.totalTime.TotalSeconds:F1}s -> {outputPath}");

            string buildSubDir = Path.Combine(outputPath, "Build");
            long totalBuildBytes = 0;
            if (Directory.Exists(buildSubDir))
            {
                foreach (string file in Directory.GetFiles(buildSubDir))
                {
                    var fi = new FileInfo(file);
                    totalBuildBytes += fi.Length;
                    sb.AppendLine($"  - Build/{fi.Name}: {fi.Length / 1024f:F1} KB ({fi.Length / (1024f * 1024f):F2} MB)");
                }
            }

            sb.AppendLine($"  Total Download Payload (Build/): {totalBuildBytes / (1024f * 1024f):F2} MB");
            if (File.Exists(zipPath))
            {
                float zipMb = new FileInfo(zipPath).Length / (1024f * 1024f);
                sb.AppendLine($"  ZIP Package Created: {zipPath} ({zipMb:F2} MB)");
            }

            sb.AppendLine("  Next: Double-click 'RunWebGL_Localhost.bat' in the project root to play immediately in your browser!");
            Debug.Log(sb.ToString());
        }
    }
}
#endif
