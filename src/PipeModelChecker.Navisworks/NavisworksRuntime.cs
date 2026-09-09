using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PipeModelChecker.Navisworks
{
    internal static class NavisworksRuntime
    {
        private static string _installDirectory;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        public static string Configure()
        {
            if (!string.IsNullOrWhiteSpace(_installDirectory))
                return _installDirectory;

            var installDirectory = Locate();
            if (installDirectory == null)
                throw new DirectoryNotFoundException("未找到 Navisworks Manage 2024 安装目录。可设置 NAVISWORKS_INSTALL_DIR 环境变量。");

            var apiPath = Path.Combine(installDirectory, "Autodesk.Navisworks.Api.dll");
            var controlsPath = Path.Combine(installDirectory, "Autodesk.Navisworks.Controls.dll");
            if (!File.Exists(apiPath) || !File.Exists(controlsPath))
                throw new FileNotFoundException("Navisworks 官方 .NET API DLL 不完整。", installDirectory);

            _installDirectory = installDirectory;
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            SetDllDirectory(installDirectory);
            var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            if (currentPath.IndexOf(installDirectory, StringComparison.OrdinalIgnoreCase) < 0)
                Environment.SetEnvironmentVariable("PATH", installDirectory + Path.PathSeparator + currentPath);
            return installDirectory;
        }

        private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            if (string.IsNullOrWhiteSpace(_installDirectory))
                return null;
            var name = new AssemblyName(args.Name).Name + ".dll";
            var path = Path.Combine(_installDirectory, name);
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }

        private static string Locate()
        {
            var candidates = new List<string>();
            var fromEnvironment = Environment.GetEnvironmentVariable("NAVISWORKS_INSTALL_DIR");
            if (!string.IsNullOrWhiteSpace(fromEnvironment))
                candidates.Add(fromEnvironment);
            candidates.Add(@"E:\auto\Navisworks Manage 2024");

            foreach (var registryView in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, registryView))
                    using (var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (uninstall == null) continue;
                        foreach (var subKeyName in uninstall.GetSubKeyNames())
                        {
                            using (var subKey = uninstall.OpenSubKey(subKeyName))
                            {
                                var displayName = Convert.ToString(subKey?.GetValue("DisplayName"));
                                if (displayName == null || displayName.IndexOf("Navisworks Manage 2024", StringComparison.OrdinalIgnoreCase) < 0)
                                    continue;
                                var location = Convert.ToString(subKey.GetValue("InstallLocation"));
                                if (!string.IsNullOrWhiteSpace(location))
                                    candidates.Add(location);
                            }
                        }
                    }
                }
                catch
                {
                    // Registry discovery is best-effort; all candidates are validated below.
                }
            }

            foreach (var candidate in candidates)
            {
                var direct = ValidateCandidate(candidate);
                if (direct != null) return direct;
                var child = ValidateCandidate(Path.Combine(candidate ?? string.Empty, "Navisworks Manage 2024"));
                if (child != null) return child;
            }
            return null;
        }

        private static string ValidateCandidate(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return null;
            var full = Path.GetFullPath(candidate.Trim().TrimEnd(Path.DirectorySeparatorChar));
            return File.Exists(Path.Combine(full, "Autodesk.Navisworks.Api.dll")) &&
                   File.Exists(Path.Combine(full, "Autodesk.Navisworks.Controls.dll"))
                ? full
                : null;
        }
    }
}
