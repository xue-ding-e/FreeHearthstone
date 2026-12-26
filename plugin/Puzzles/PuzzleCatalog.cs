using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// The in-game puzzle library: every community/examples document embedded in the plugin, plus optional local design
// files dropped into <reports>/puzzles/*.json (useful while designing a puzzle). Pure: the embedded resources are read
// from whichever assembly this type lives in, so the no-client tests load the same resources.
internal sealed class PuzzleEntry
{
    internal string Id;
    internal string Source;   // "built-in" or "local"
    internal string Path;     // local file path, null for a built-in
    internal PuzzleSpec Spec;
    internal string Title => Spec.Title;
}

internal static class PuzzleCatalog
{
    internal const string ResourcePrefix = "SoloStone.Puzzles.";
    private const string LocalPrefix = "local:";
    internal static readonly List<PuzzleEntry> All = new List<PuzzleEntry>();
    internal static readonly List<string> Errors = new List<string>();

    internal static void Refresh(string extraDirectory)
    {
        All.Clear();
        Errors.Clear();
        var assembly = typeof(PuzzleCatalog).Assembly;
        string[] names = assembly.GetManifestResourceNames();
        Array.Sort(names, StringComparer.Ordinal);
        foreach (string name in names) {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                continue;
            string id = name.Substring(ResourcePrefix.Length, name.Length - ResourcePrefix.Length - ".json".Length);
            try {
                using (Stream stream = assembly.GetManifestResourceStream(name)) {
                    if (stream == null) throw new PuzzleException("missing_resource");
                    Add(id, "built-in", null, PuzzleDocument.Read(stream));
                }
            }
            catch (Exception error) when (!(error is OutOfMemoryException)) {
                Errors.Add(id + ": " + Message(error));
            }
        }
        if (!string.IsNullOrEmpty(extraDirectory)) {
            try {
                if (Directory.Exists(extraDirectory)) {
                    foreach (string file in Directory.EnumerateFiles(extraDirectory, "*.json").Take(512).OrderBy(path => path, StringComparer.Ordinal)) {
                        string id = LocalPrefix + Path.GetFileNameWithoutExtension(file);
                        try
                        {
                            var info = new FileInfo(file);
                            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                                (info.Directory.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > PuzzleDocument.MaxBytes)
                                throw new PuzzleException("puzzle_file");
                            using var input = info.OpenRead();
                            Add(id, "local", file, PuzzleDocument.Read(input));
                        }
                        catch (Exception error) when (!(error is OutOfMemoryException)) { Errors.Add(id + ": " + Message(error)); }
                    }
                }
            }
            catch (Exception error) when (!(error is OutOfMemoryException || error is PuzzleException)) {
                Errors.Add("puzzles folder: " + Message(error));
            }
        }
    }

    private static void Add(string id, string source, string path, PuzzleSpec spec)
    {
        // A local file must not shadow a built-in puzzle id.
        if (All.Any(entry => entry.Id == id)) { Errors.Add(id + ": duplicate puzzle id ignored"); return; }
        All.Add(new PuzzleEntry { Id = id, Source = source, Path = path, Spec = spec });
    }

    internal static void Offer(byte[] document)
    {
        const string id = "workshop:current";
        var spec = PuzzleDocument.Read(document);
        var setup = new NativePuzzleSetup(id, spec);
        setup.Validate();
        All.RemoveAll(item => item.Id == id);
        All.Insert(0, new PuzzleEntry { Id = id, Source = "workshop", Spec = spec });
    }

    internal static PuzzleEntry Find(string id) => All.FirstOrDefault(entry => entry.Id == id);

    internal static int IndexOf(string id)
    {
        for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return i;
        return -1;
    }

    internal static PuzzleEntry Next(string id)
    {
        if (All.Count == 0) return null;
        int index = IndexOf(id);
        return All[(index + 1 + All.Count) % All.Count];
    }

    private static string Message(Exception error)
    {
        if (error is PuzzleException puzzle && !string.IsNullOrEmpty(puzzle.Code)) return puzzle.Code;
        return error.GetType().Name + ": " + error.Message;
    }
}
