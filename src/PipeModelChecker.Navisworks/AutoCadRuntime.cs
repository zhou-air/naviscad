using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace PipeModelChecker.Navisworks
{
    internal static class AutoCadRuntime
    {
        public static string LocateCoreConsole()
        {
            var candidates = new List<string>();
            var environmentDirectory = Environment.GetEnvironmentVariable("AUTOCAD_2021_DIR");
            if (!string.IsNullOrWhiteSpace(environmentDirectory)) candidates.Add(environmentDirectory);
            candidates.Add(@"D:\AutoCAD 2021");
            candidates.Add(@"C:\Program Files\Autodesk\AutoCAD 2021");
            candidates.Add(@"D:\Program Files\Autodesk\AutoCAD 2021");

            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var key = baseKey.OpenSubKey(@"SOFTWARE\Autodesk\AutoCAD\R24.0"))
                    {
                        if (key == null) continue;
                        foreach (var product in key.GetSubKeyNames())
                        using (var productKey = key.OpenSubKey(product))
                        {
                            var location = Convert.ToString(productKey?.GetValue("AcadLocation"));
                            if (!string.IsNullOrWhiteSpace(location)) candidates.Add(location);
                        }
                    }
                }
                catch
                {
                    // Registry lookup is best-effort; every candidate is validated below.
                }
            }

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                var executable = Path.Combine(Path.GetFullPath(candidate), "accoreconsole.exe");
                if (File.Exists(executable)) return executable;
            }
            throw new FileNotFoundException("未找到 AutoCAD 2021 Core Console。可设置 AUTOCAD_2021_DIR 环境变量。", "accoreconsole.exe");
        }
    }
}
