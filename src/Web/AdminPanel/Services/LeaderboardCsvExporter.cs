// <copyright file="LeaderboardCsvExporter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using System.Text;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>
/// Formats the rankings of the leaderboards page as CSV, for its export button.
/// </summary>
/// <remarks>
/// Character names are chosen by players, so values which a spreadsheet would run as formula are prefixed with an apostrophe.
/// </remarks>
public static class LeaderboardCsvExporter
{
    private const string MiniGameHeader = "Rank,Character,Class,TotalScore,BestScore,Games";

    private const string CharacterHeader = "Rank,Character,Class,Resets,MasterLevel,Level";

    /// <summary>
    /// Formats the entries of a mini game leaderboard.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The CSV text, with a header line.</returns>
    public static string Format(IReadOnlyList<MiniGameLeaderboardEntry> entries)
    {
        var builder = new StringBuilder(MiniGameHeader).Append("\r\n");
        foreach (var entry in entries)
        {
            AppendLine(builder, entry.Rank, entry.CharacterName, entry.ClassName, entry.TotalScore, entry.BestScore, entry.GameCount);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Formats a ranking of characters by their level; the rank is the position in the list.
    /// </summary>
    /// <param name="ranking">The ranked characters.</param>
    /// <returns>The CSV text, with a header line.</returns>
    public static string Format(IReadOnlyList<CharacterSummary> ranking)
    {
        var builder = new StringBuilder(CharacterHeader).Append("\r\n");
        for (var index = 0; index < ranking.Count; index++)
        {
            var entry = ranking[index];
            AppendLine(builder, index + 1, entry.Name, entry.CharacterClassName, entry.Resets, entry.MasterLevel, entry.Level);
        }

        return builder.ToString();
    }

    private static void AppendLine(StringBuilder builder, int rank, string characterName, string className, long first, long second, long third)
    {
        builder.Append(string.Join(
            ',',
            rank.ToString(CultureInfo.InvariantCulture),
            Escape(characterName),
            Escape(className),
            first.ToString(CultureInfo.InvariantCulture),
            second.ToString(CultureInfo.InvariantCulture),
            third.ToString(CultureInfo.InvariantCulture)));
        builder.Append("\r\n");
    }

    private static string Escape(string? value)
    {
        value ??= string.Empty;

        // Neutralize values which spreadsheet applications would interpret as formula.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
        {
            value = "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return value;
    }
}
