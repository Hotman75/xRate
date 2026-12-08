using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Models;
using xRate.Core.Text;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using xRateExt.Commands;
using xRateExt.Helpers;

namespace xRateExt.Items;

/// <summary>Maps a <see cref="PaletteRow"/> to a Command Palette <see cref="ListItem"/>.</summary>
internal sealed class ListItemFactory
{
    private readonly PaletteCommandFactory _commands;
    private readonly ISyncTexts _syncTexts;
    private readonly ICommand? _refreshCommand;
    private readonly Func<PaletteDetailsSeed, ConversionResult?, IReadOnlyList<PaletteAction>, IDetails?>? _details;

    /// <param name="commands">Converts the row actions to commands.</param>
    /// <param name="syncTexts">Texts of the sync suffix and badges.</param>
    /// <param name="refreshCommand">"Refresh rates" command appended to the menu of the rate rows (null: none).</param>
    /// <param name="details">Details pane of the rows carrying a <see cref="PaletteRow.Details"/> seed (null: no pane).</param>
    public ListItemFactory(
        PaletteCommandFactory commands, ISyncTexts syncTexts, ICommand? refreshCommand = null,
        Func<PaletteDetailsSeed, ConversionResult?, IDetails?>? details = null)
        : this(commands, syncTexts, refreshCommand, IgnoringMenu(details))
    {
    }

    /// <param name="commands">Converts the row actions to commands.</param>
    /// <param name="syncTexts">Texts of the sync suffix and badges.</param>
    /// <param name="refreshCommand">"Refresh rates" command appended to the menu of the rate rows (null: none).</param>
    /// <param name="details">
    /// Details pane of the rows carrying a <see cref="PaletteRow.Details"/> seed, given the row menu (pane buttons);
    /// null: no pane.
    /// </param>
    public ListItemFactory(
        PaletteCommandFactory commands, ISyncTexts syncTexts, ICommand? refreshCommand,
        Func<PaletteDetailsSeed, ConversionResult?, IReadOnlyList<PaletteAction>, IDetails?>? details)
    {
        _commands = commands;
        _syncTexts = syncTexts;
        _refreshCommand = refreshCommand;
        _details = details;
    }

    /// <summary>
    /// Builds the item of <paramref name="row"/>. <paramref name="sync"/>: conversion whose sync state is shown
    /// (suffix of the subtitle, Offline / Update failed badges) when <see cref="PaletteRow.WithSyncInfo"/> is set.
    /// A row with a Details pane keeps a light subtitle: its freshness moves to the pane, only the badges stay.
    /// </summary>
    public ListItem Create(PaletteRow row, ConversionResult? sync = null)
    {
        var (icon, title) = CurrencyIconProvider.Resolve(row.Icon?.Value, row.Title, GlyphFor(row));

        IDetails? details = row.Details is { } seed && _details is not null ? _details(seed, sync, row.More) : null;

        string subtitle = row.Subtitle;
        var tags = new List<ITag>();
        foreach (PaletteTag tag in row.Tags) tags.Add(TagPalette.ToTag(tag));

        if (row.WithSyncInfo && sync is not null)
        {
            if (details is null)
            {
                subtitle = SyncInfoPresenter.AppendSuffix(subtitle, SyncInfoPresenter.BuildSuffix(sync, _syncTexts), _syncTexts.Separator);
            }
            tags.AddRange(SyncInfoPresenter.BuildTags(sync, _syncTexts));
        }

        var more = new List<IContextItem>();
        foreach (var action in row.More)
        {
            more.Add(ContextItem(action));
        }

        if (_refreshCommand is not null && ShowsRefresh(row.Kind))
        {
            more.Add(new CommandContextItem(_refreshCommand));
        }

        var item = new ListItem(_commands.Create(row.Primary))
        {
            Title = title,
            Subtitle = subtitle,
            Icon = icon,
            Tags = tags.ToArray(),
            Section = row.Section ?? string.Empty,
            MoreCommands = more.ToArray()
        };
        if (details is not null) item.Details = details;
        if (!string.IsNullOrEmpty(row.TextToSuggest)) item.TextToSuggest = row.TextToSuggest;
        return item;
    }

    /// <summary>Pane builder of the older signature: the row menu is not used (no pane buttons).</summary>
    private static Func<PaletteDetailsSeed, ConversionResult?, IReadOnlyList<PaletteAction>, IDetails?>? IgnoringMenu(
        Func<PaletteDetailsSeed, ConversionResult?, IDetails?>? details) =>
        details is null ? null : (seed, sync, _) => details(seed, sync);

    /// <summary>Menu entry of <paramref name="action"/>, with its shortcut and critical style when it has them.</summary>
    private CommandContextItem ContextItem(PaletteAction action)
    {
        var item = new CommandContextItem(_commands.Create(action)) { IsCritical = action.IsCritical };
        if (action.Shortcut is { } shortcut) item.RequestedShortcut = KeyChordMapper.Map(shortcut);
        return item;
    }

    private static bool ShowsRefresh(PaletteRowKind kind) =>
        kind is PaletteRowKind.Result or PaletteRowKind.Rate or PaletteRowKind.Term
            or PaletteRowKind.Source or PaletteRowKind.Favorite;

    /// <summary>
    /// Fallback glyph of a row without a currency icon, as in v1: E8EF hint, E825 rate with a value and catalog
    /// currency, E94E pending rate ("1 EUR = ... USD"), result and informative rows, E946 catalog header, E783 error.
    /// E9D2 history range, E81C recent conversion, EA8F alert, links by destination.
    /// </summary>
    private static string GlyphFor(PaletteRow row) => row.Kind switch
    {
        PaletteRowKind.Hint => "\uE8EF",
        PaletteRowKind.Rate when row.Primary.Kind == PaletteActionKind.CopyText => "\uE825",
        PaletteRowKind.Currency => "\uE825",
        PaletteRowKind.Header => "\uE946",
        PaletteRowKind.Error => "\uE783",
        PaletteRowKind.History => "\uE9D2",
        PaletteRowKind.Conversion => "\uE81C",
        PaletteRowKind.Alert => "\uEA8F",
        PaletteRowKind.Link => LinkGlyph(row.Primary.Kind),
        _ => "\uE94E" // Info, pending, Rate without value, Result, Term, Source, Favorite
    };

    /// <summary>Glyph of a link row, by the page it opens.</summary>
    private static string LinkGlyph(PaletteActionKind kind) => kind switch
    {
        PaletteActionKind.OpenClipboard => "\uE77F",
        PaletteActionKind.OpenRecentConversions => "\uE81C",
        PaletteActionKind.OpenAlerts => "\uEA8F",
        PaletteActionKind.OpenFees => "\uE8C7",
        PaletteActionKind.LaunchApp => "\uE710",
        _ => "\uE94E",
    };
}
