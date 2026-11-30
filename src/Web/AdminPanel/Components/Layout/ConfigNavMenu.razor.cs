// <copyright file="ConfigNavMenu.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Navigation menu of the admin panel.
/// </summary>
public partial class ConfigNavMenu
{
    private bool _expandGameConfig;

    /// <summary>
    /// Gets or sets the game configuration identifier.
    /// </summary>
    [Parameter]
    [Required]
    public Guid GameConfigurationId { get; set; }

    [Inject]
    private NavigationHistory NavigationHistory { get; set; } = null!;

    /// <summary>
    /// Gets the categories of the game configuration, grouped like the entries of this menu.
    /// </summary>
    /// <param name="gameConfigurationId">The identifier of the game configuration. When it's unknown, the entries which need it are left out.</param>
    /// <returns>The category groups, in display order.</returns>
    public static IReadOnlyList<CategoryGroup> GetCategoryGroups(Guid? gameConfigurationId)
    {
        var gameEntries = new List<CategoryEntry>();
        if (gameConfigurationId is { } configurationId)
        {
            gameEntries.Add(new(Resources.General, $"edit-config/{typeof(GameConfiguration).FullName}/{configurationId}/hide-collections", "cog", typeof(GameConfiguration)));
        }

        gameEntries.AddRange(
        [
            GridEntry<MonsterDefinition>(Resources.Monsters, "bug"),
            new(Resources.MerchantStores, "merchants/", "cart", null),
            new(Resources.CashShopCatalog, "cash-shop-catalog", "dollar", null, true),
            GridEntry<CharacterClass>(Resources.CharacterClasses, "people"),
            GridEntry<Skill>(Resources.Skills, "bolt"),
            GridEntry<ItemDefinition>(Resources.Items, "box"),
            GridEntry<ItemOptionDefinition>(ModelResourceProvider.GetPluralizedTypeCaption<ItemOptionDefinition>(), "list"),
            GridEntry<ItemOptionType>(ModelResourceProvider.GetPluralizedTypeCaption<ItemOptionType>(), "tags"),
            GridEntry<ItemSetGroup>(ModelResourceProvider.GetPluralizedTypeCaption<ItemSetGroup>(), "layers"),
            GridEntry<DropItemGroup>(Resources.DropItemGroups, "random"),
            new(Resources.ItemDrops, "edit-item-drops", "target", null),
            GridEntry<GameMapDefinition>(Resources.GameMaps, "map"),
            GridEntry<MiniGameDefinition>(Resources.MiniGames, "flag"),
            GridEntry<WarpInfo>(Resources.WarpList, "location"),
            GridEntry<JewelMix>(Resources.JewelMixes, "aperture"),
        ]);

        return
        [
            new(Resources.ConfigCategoryGroupServer, [
                new(Resources.System, $"edit-config/{typeof(SystemConfiguration).FullName}/", "monitor", typeof(SystemConfiguration)),
                GridEntry<GameClientDefinition>(Resources.GameClients, "laptop"),
            ]),
            new(Resources.ConfigCategoryGroupGame, gameEntries),
            new(Resources.ConfigCategoryGroupTools, [
                new(Resources.ContentActivation, "content-activation", "circle-check", null),
                new(Resources.EffectTimes, "effect-times", "timer", null),
                new(Resources.Plugins, "plugins", "puzzle-piece", null),
                new(Resources.ChatCommands, "chat-commands", "terminal", null),
                new(Resources.MapEditor, "map-editor", "globe", null),
                new(Resources.TerrainEditor, "terrain-editor", "brush", null),
            ]),
            new(Resources.ConfigCategoryGroupAdvanced, [
                new(Resources.FullConfiguration, $"edit-config/{typeof(GameConfiguration).FullName}/", "wrench", typeof(GameConfiguration)),
            ]),
        ];
    }

    private static CategoryEntry GridEntry<T>(string caption, string icon)
        => new(caption, $"edit-config-grid/{typeof(T).FullName}/", icon, typeof(T));

    private void ToggleGameConfig()
    {
        this._expandGameConfig = !this._expandGameConfig;
    }

    /// <summary>
    /// A group of configuration categories, e.g. the game data or the server settings.
    /// </summary>
    /// <param name="Caption">The caption of the group.</param>
    /// <param name="Entries">The entries of the group.</param>
    public sealed record CategoryGroup(string Caption, IReadOnlyList<CategoryEntry> Entries);

    /// <summary>
    /// A configuration category which links to its editor.
    /// </summary>
    /// <param name="Caption">The caption of the category.</param>
    /// <param name="Href">The relative link to the editor of the category.</param>
    /// <param name="Icon">The name of the open iconic icon, without the <c>oi-</c> prefix.</param>
    /// <param name="ConfigType">The edited configuration type, if the category edits one type with the generic editors.</param>
    /// <param name="IsAdministratorOnly">If set to <c>true</c>, the category is only shown to administrators.</param>
    public sealed record CategoryEntry(string Caption, string Href, string Icon, Type? ConfigType, bool IsAdministratorOnly = false);
}