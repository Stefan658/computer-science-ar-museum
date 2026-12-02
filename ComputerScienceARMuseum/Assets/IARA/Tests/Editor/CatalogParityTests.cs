using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Iara.Content;
using NUnit.Framework;
using UnityEngine;

namespace Iara.Tests
{
    public sealed class CatalogParityTests
    {
        [TestCase("valid", true, true)]
        [TestCase("exhibit-case", false, false)]
        [TestCase("category-case", false, false)]
        [TestCase("marker-case", false, false)]
        [TestCase("model-case", false, false)]
        [TestCase("demo-case", false, false)]
        [TestCase("source-case", false, false)]
        [TestCase("invalid-date", false, false)]
        [TestCase("future-date", true, false)]
        public void PowerShellAndRuntimeAgreeOnCanonicalIdsAndDateFormat(string change, bool runtimeAccepts, bool editorialAccepts)
        {
            var repository = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../.."));
            var text = File.ReadAllText(Path.Combine(repository, "content/catalog/museum_catalog.json"));
            switch (change)
            {
                case "exhibit-case": text = text.Replace("\"ENC-01\"", "\"enc-01\""); break;
                case "category-case": text = text.Replace("\"cryptography\"", "\"Cryptography\""); break;
                case "marker-case": text = text.Replace("\"marker_enigma\"", "\"MARKER_ENIGMA\""); break;
                case "model-case": text = text.Replace("\"enigma\"", "\"Enigma\""); break;
                case "demo-case": text = text.Replace("\"enigma_signal_path\"", "\"ENIGMA_SIGNAL_PATH\""); break;
                case "source-case": text = text.Replace("\"ENC-01-S1\"", "\"enc-01-S1\""); break;
                case "invalid-date": text = text.Replace("2026-11-20", "2026-02-30"); break;
                case "future-date": text = text.Replace("2026-11-20", DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd")); break;
            }
            if (runtimeAccepts) Assert.DoesNotThrow(() => MuseumCatalog.Parse(text));
            else Assert.Throws<FormatException>(() => MuseumCatalog.Parse(text));
            var fixtures = Path.Combine(UnityEngine.Application.dataPath, "../Library/Stabilization/Parity");
            Directory.CreateDirectory(fixtures);
            var fixture = Path.GetFullPath(Path.Combine(fixtures, change + ".json"));
            File.WriteAllText(fixture, text, new UTF8Encoding(false));
            var validator = Path.Combine(repository, "scripts/Validate-Catalog.ps1");
            var start = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -File \"" + validator + "\" -Mode Content -CatalogPath \"" + fixture + "\" -SkipBundledCheck")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = Process.Start(start))
            {
                var output = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
                Assert.That(process.WaitForExit(30000), Is.True, "Validator timed out.");
                var evidence = output.Result + errors.Result;
                File.WriteAllText(Path.Combine(fixtures, change + ".log"), evidence);
                StringAssert.Contains("CATALOG VALIDATION", evidence, "Do not mistake policy/process failures for rejection of content.");
                Assert.That(process.ExitCode, Is.EqualTo(editorialAccepts ? 0 : 1), evidence);
            }
        }
    }
}
