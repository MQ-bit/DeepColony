using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

// 어셈블리로 나누지 않은 경계를 대신 지킨다
public class StructureTests
{
    const string StateWrite = @"\b(?:State|St|st)\.\w+(?:\[[^\]]*\])?\s*(?:[-+*/]?=(?![=>])|\+\+|--)";
    const string Screen = "UIElements|GameHud|HudPanel|GameBootstrap|WorldView|SoundManager";

    // 시작 배경과 시설 데모는 보여 줄 기지를 꾸미려고 상태를 직접 채운다
    [TestCase("UI", StateWrite, "TitleBackdrop.cs")]
    [TestCase("Ingame", StateWrite, "BuildingDemo.cs")]
    [TestCase("Outgame", StateWrite, "")]
    [TestCase("UI", "UnityWebRequest", "")]
    [TestCase("Ingame", "UnityWebRequest", "")]
    [TestCase("Outgame", "UnityWebRequest", "SupabaseApi.cs")]
    [TestCase("Outgame", Screen, "")]
    public void Folder_DoesNotUse(string folder, string pattern, string except)
    {
        var found = Directory.GetFiles("Assets/01_Script/" + folder, "*.cs", SearchOption.AllDirectories)
            .Where(p => Path.GetFileName(p) != except)
            .SelectMany(p => File.ReadAllLines(p).Select((line, i) => (line, at: $"{Path.GetFileName(p)}:{i + 1}")))
            .Where(x => !x.line.TrimStart().StartsWith("//") && Regex.IsMatch(x.line, pattern))
            .Select(x => x.at);
        CollectionAssert.IsEmpty(found);
    }
}
