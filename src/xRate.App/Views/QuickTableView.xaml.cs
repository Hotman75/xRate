using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Conversions;

namespace xRate.App.Views;

/// <summary>
/// Shows a <see cref="QuickTable"/>: each direction is a header ("EUR → USD") over four lines, the round amount on the
/// left and the converted amount right-aligned. Built once from strings (the flyout is one-shot).
/// </summary>
public sealed partial class QuickTableView : UserControl
{
    public QuickTableView(QuickTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        InitializeComponent();
        AutomationProperties.SetName(TableRoot, table.AccessibleName);
        Fill(ForwardTable, table.ForwardHeader, table.Forward);
        Fill(ReverseTable, table.ReverseHeader, table.Reverse);
    }

    private void Fill(Grid grid, string header, IReadOnlyList<QuickTableRow> rows)
    {
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        AutomationProperties.SetName(grid, header);

        var title = new TextBlock { Text = header, Style = StyleOf("QuickTableHeaderStyle") };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        Add(grid, title, row: 0, column: 0, columnSpan: 2);

        Style fromStyle = StyleOf("QuickTableFromStyle");
        Style toStyle = StyleOf("QuickTableToStyle");
        for (int i = 0; i < rows.Count; i++)
        {
            Add(grid, new TextBlock { Text = rows[i].FromText, Style = fromStyle }, row: i + 1, column: 0);
            Add(grid, new TextBlock { Text = rows[i].ToText, Style = toStyle }, row: i + 1, column: 1);
        }
    }

    private Style StyleOf(string key) => (Style)Resources[key];

    private static void Add(Grid grid, FrameworkElement element, int row, int column, int columnSpan = 1)
    {
        while (grid.RowDefinitions.Count <= row)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        grid.Children.Add(element);
    }
}
