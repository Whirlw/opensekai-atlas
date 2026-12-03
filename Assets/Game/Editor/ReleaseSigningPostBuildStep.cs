#if UNITY_ANDROID
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OpenSekai.EditorTools
{
    /// <summary>
    /// Puts the v1 signature at the front of the built APK and signs v2 again over the result.
    /// </summary>
    /// <remarks>
    /// The Gradle plugin appends <c>META-INF/MANIFEST.MF</c> and the signature files after every
    /// other entry, so front-to-back readers find no manifest and report "no signature files"
    /// (some third-party installers on Android 17 refuse the APK that way). The v1 files are moved
    /// first unchanged, which keeps them valid, and apksigner's <c>--append-signature</c> adds a v2
    /// signature with the same key while leaving those entries where they are.
    /// </remarks>
    public sealed class ReleaseSigningPostBuildStep : IPostprocessBuildWithReport
    {
        private const string KEYSTORE_PASSWORD_VARIABLE = "OPENSEKAI_KEYSTORE_PASS";
        private const string KEY_PASSWORD_VARIABLE = "OPENSEKAI_KEY_PASS";
        private const string IN_PROJECT_PREFIX = "{inproject}:";

        /// <summary>Runs after the other post-processors, once the APK is final.</summary>
        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.Android
                || !PlayerSettings.Android.useCustomKeystore)
            {
                return;
            }

            string apkPath = report.summary.outputPath;
            if (string.IsNullOrEmpty(apkPath) || !File.Exists(apkPath)
                || !apkPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Apply(apkPath);
        }

        /// <summary>Reorders and re-signs <paramref name="apkPath"/> in place.</summary>
        public static void Apply(string apkPath)
        {
            string workDirectory = Path.Combine(Path.GetTempPath(), "opensekai-apk-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDirectory);
            try
            {
                string reordered = Path.Combine(workDirectory, "reordered.apk");
                string signed = Path.Combine(workDirectory, "signed.apk");
                ApkJarSignatureOrder.MoveSignatureEntriesFirst(apkPath, reordered);

                string java = ResolveJava();
                string apksigner = ResolveApksignerJar();
                string keystore = ResolveKeystorePath(PlayerSettings.Android.keystoreName);
                var environment = new Dictionary<string, string>
                {
                    { KEYSTORE_PASSWORD_VARIABLE, PlayerSettings.Android.keystorePass },
                    { KEY_PASSWORD_VARIABLE, PlayerSettings.Android.keyaliasPass },
                };

                Run(java, environment, "-jar", apksigner, "sign",
                    "--ks", keystore,
                    "--ks-key-alias", PlayerSettings.Android.keyaliasName,
                    "--ks-pass", "env:" + KEYSTORE_PASSWORD_VARIABLE,
                    "--key-pass", "env:" + KEY_PASSWORD_VARIABLE,
                    "--append-signature",
                    "--v1-signing-enabled", "false",
                    "--v2-signing-enabled", "true",
                    "--v3-signing-enabled", "false",
                    "--out", signed,
                    reordered);

                // apksigner checks v1 only for a minSdk below 24; see docs/operations/release.md.
                string verify = Run(java, null, "-jar", apksigner, "verify", "-v", "--min-sdk-version", "23", signed);
                if (!verify.Contains("Verified using v1 scheme (JAR signing): true")
                    || !verify.Contains("Verified using v2 scheme (APK Signature Scheme v2): true"))
                {
                    throw new BuildFailedException("[ReleaseSigning] re-signed APK lacks a v1 or v2 signature:\n" + verify);
                }

                if (!ApkJarSignatureOrder.SignatureEntriesFirst(signed))
                {
                    throw new BuildFailedException("[ReleaseSigning] apksigner moved the v1 signature entries away from the front.");
                }

                File.Copy(signed, apkPath, true);
                Debug.Log("[ReleaseSigning] moved the v1 signature to the front and signed v2 again: " + apkPath);
            }
            finally
            {
                Directory.Delete(workDirectory, true);
            }
        }

        private static string ResolveKeystorePath(string keystoreName)
        {
            string name = keystoreName ?? string.Empty;
            if (name.StartsWith(IN_PROJECT_PREFIX, StringComparison.Ordinal))
            {
                name = name.Substring(IN_PROJECT_PREFIX.Length).Trim();
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.IsPathRooted(name) ? name : Path.Combine(projectRoot, name);
            if (!File.Exists(path))
            {
                throw new BuildFailedException("[ReleaseSigning] keystore not found: " + path);
            }

            return path;
        }

        private static string ResolveJava()
        {
            string jdk = AndroidExternalToolsSettings.jdkRootPath;
            if (string.IsNullOrEmpty(jdk) || !Directory.Exists(jdk))
            {
                jdk = Path.Combine(AndroidPlayerDirectory(), "OpenJDK");
            }

            string java = Path.Combine(jdk, "bin", Application.platform == RuntimePlatform.WindowsEditor ? "java.exe" : "java");
            if (!File.Exists(java))
            {
                throw new BuildFailedException("[ReleaseSigning] java not found: " + java);
            }

            return java;
        }

        private static string ResolveApksignerJar()
        {
            string sdk = AndroidExternalToolsSettings.sdkRootPath;
            if (string.IsNullOrEmpty(sdk) || !Directory.Exists(sdk))
            {
                sdk = Path.Combine(AndroidPlayerDirectory(), "SDK");
            }

            string buildTools = Path.Combine(sdk, "build-tools");
            string jar = Directory.Exists(buildTools)
                ? Directory.GetDirectories(buildTools)
                    .Select(d => new { Path = Path.Combine(d, "lib", "apksigner.jar"), Version = ParseVersion(Path.GetFileName(d)) })
                    .Where(c => File.Exists(c.Path))
                    .OrderByDescending(c => c.Version)
                    .Select(c => c.Path)
                    .FirstOrDefault()
                : null;
            if (jar == null)
            {
                throw new BuildFailedException("[ReleaseSigning] no build-tools/*/lib/apksigner.jar under " + sdk);
            }

            return jar;
        }

        private static string AndroidPlayerDirectory()
        {
            return BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None);
        }

        private static Version ParseVersion(string text)
        {
            return Version.TryParse(text, out Version version) ? version : new Version(0, 0);
        }

        private static string Run(string fileName, IDictionary<string, string> environment, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = string.Join(" ", arguments.Select(Quote)),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            if (environment != null)
            {
                foreach (KeyValuePair<string, string> pair in environment)
                {
                    startInfo.EnvironmentVariables[pair.Key] = pair.Value;
                }
            }

            using (Process process = Process.Start(startInfo))
            {
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                string all = output + error.Result;
                if (process.ExitCode != 0)
                {
                    throw new BuildFailedException("[ReleaseSigning] apksigner " + arguments[2] + " failed ("
                        + process.ExitCode + "):\n" + all);
                }

                return all;
            }
        }

        private static string Quote(string argument)
        {
            return "\"" + argument.Replace("\"", "\\\"") + "\"";
        }
    }
}
#endif
