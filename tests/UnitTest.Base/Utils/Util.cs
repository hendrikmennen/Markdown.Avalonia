using Avalonia.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnitTest.Base.Utils
{
    public static class Util
    {
        public static string[] GetTextNames()
        {
            var caller = Assembly.GetCallingAssembly();
            var resourceDir = Path.Combine(
                                Path.GetDirectoryName(caller.Location)
                                    ?? throw new InvalidOperationException("get directory name"),
                                "Texts");

            return Directory.GetFiles(resourceDir)
                            .Select(path => Path.GetFileName(path))
                            .ToArray();
        }

        public static string LoadText(string name)
        {
            var caller = Assembly.GetCallingAssembly();
            var resourceFile = Path.Combine(
                                Path.GetDirectoryName(caller.Location)
                                    ?? throw new InvalidOperationException("get directory name"),
                                "Texts",
                                name);

            using var reader = File.OpenText(resourceFile);

            return reader.ReadToEnd();
        }

        public static IEnumerable<T> FindControlsByClassName<T>(Control ctrl, string classNm) where T : Control
        {
            if (ctrl.Classes.Contains(classNm))
                yield return (T)ctrl;

            if (ctrl is Panel panel)
            {
                foreach (var rs in panel.Children.SelectMany(p => FindControlsByClassName<T>(p, classNm)))
                    yield return rs;
            }
        }
    }
}
