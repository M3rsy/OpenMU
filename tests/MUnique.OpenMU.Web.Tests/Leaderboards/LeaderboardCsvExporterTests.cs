// <copyright file="LeaderboardCsvExporterTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Leaderboards;

using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Tests for the <see cref="LeaderboardCsvExporter"/>.
/// </summary>
[TestFixture]
public class LeaderboardCsvExporterTests
{
    /// <summary>
    /// A mini game leaderboard is written with its score columns, and names which a spreadsheet
    /// would run as formula are neutralized.
    /// </summary>
    [Test]
    public void MiniGameLeaderboardIsWrittenWithScores()
    {
        var csv = LeaderboardCsvExporter.Format(
        [
            new MiniGameLeaderboardEntry(1, "Knight", "Dark Knight", 1350, 250, 2),
            new MiniGameLeaderboardEntry(2, "=cmd", "Elf, Muse", 200, 200, 1),
        ]);

        Assert.That(csv, Is.EqualTo(
            "Rank,Character,Class,TotalScore,BestScore,Games\r\n"
            + "1,Knight,Dark Knight,1350,250,2\r\n"
            + "2,'=cmd,\"Elf, Muse\",200,200,1\r\n"));
    }

    /// <summary>
    /// A character ranking is written with resets, master level and level.
    /// </summary>
    [Test]
    public void CharacterRankingIsWrittenWithLevels()
    {
        var csv = LeaderboardCsvExporter.Format(new CharacterSummary[]
        {
            new("Master", "Soul Master", 400, 50, 3),
        });

        Assert.That(csv, Is.EqualTo(
            "Rank,Character,Class,Resets,MasterLevel,Level\r\n"
            + "1,Master,Soul Master,3,50,400\r\n"));
    }
}
