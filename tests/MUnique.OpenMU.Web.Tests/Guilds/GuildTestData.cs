// <copyright file="GuildTestData.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Guilds;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;

using BasicModel = MUnique.OpenMU.Persistence.BasicModel;
using GuildPosition = MUnique.OpenMU.Interfaces.GuildPosition;

/// <summary>
/// Creates guild test data in a persistence context provider.
/// </summary>
internal static class GuildTestData
{
    /// <summary>
    /// Creates a guild.
    /// </summary>
    /// <param name="persistence">The persistence context provider.</param>
    /// <param name="name">The name of the guild.</param>
    /// <param name="score">The score of the guild.</param>
    /// <param name="allianceMasterId">The identifier of the alliance master guild, if the guild is part of an alliance.</param>
    /// <returns>The identifier of the created guild.</returns>
    public static async Task<Guid> CreateGuildAsync(IPersistenceContextProvider persistence, string name, int score = 0, Guid? allianceMasterId = null)
    {
        using var context = persistence.CreateNewGuildContext();
        var guild = context.CreateNew<Guild>();
        guild.Name = name;
        guild.Score = score;
        if (allianceMasterId is { } masterId)
        {
            guild.AllianceGuild = await context.GetByIdAsync<Guild>(masterId).ConfigureAwait(false);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
        return guild.Id;
    }

    /// <summary>
    /// Adds a member with a character to a guild.
    /// </summary>
    /// <param name="persistence">The persistence context provider.</param>
    /// <param name="guildId">The identifier of the guild.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <param name="position">The position of the member.</param>
    /// <param name="level">The level of the character.</param>
    /// <param name="accountLoginName">The login name of the account of the character; no account is created if it's <see langword="null"/>.</param>
    /// <returns>The identifier of the character.</returns>
    public static async Task<Guid> AddMemberAsync(IPersistenceContextProvider persistence, Guid guildId, string characterName, GuildPosition position, int level = 1, string? accountLoginName = null)
    {
        using var playerContext = persistence.CreateNewPlayerContext(new GameConfiguration());
        var character = playerContext.CreateNew<Character>();
        character.Name = characterName;
        character.Attributes.Add(new BasicModel.StatAttribute(Stats.Level, level));
        if (accountLoginName is not null)
        {
            var account = playerContext.CreateNew<Account>();
            account.LoginName = accountLoginName;
            account.Characters.Add(character);
        }

        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        using var guildContext = persistence.CreateNewGuildContext();
        var member = guildContext.CreateNew<GuildMember>(character.Id);
        member.Status = position;
        member.GuildId = guildId;
        var guild = await guildContext.GetByIdAsync<Guild>(guildId).ConfigureAwait(false);
        guild!.Members.Add(member);
        await guildContext.SaveChangesAsync().ConfigureAwait(false);
        return character.Id;
    }
}
