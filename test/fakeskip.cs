using System;
using System.IO;

// Test-Double fuer comskip.exe: schreibt die Argumente in fakeskip.out neben der EXE.
internal static class FakeSkip
{
    private static int Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        File.AppendAllText(Path.Combine(dir, "fakeskip.out"),
            DateTime.Now.ToString("HH:mm:ss.fff") + " args=" + string.Join(" | ", args) + Environment.NewLine);
        // comskip erzeugt normalerweise <name>.txt neben der Aufnahme
        foreach (string a in args)
        {
            string t = a.Trim('"');
            if (t.EndsWith(".ts", StringComparison.OrdinalIgnoreCase) && File.Exists(t))
            {
                File.WriteAllText(Path.ChangeExtension(t, ".txt"), "fakeskip");
                break;
            }
        }
        return 0;
    }
}
