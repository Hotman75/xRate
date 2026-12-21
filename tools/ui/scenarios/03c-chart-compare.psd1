# 03c-chart-compare: Compare mode (--compare=GBP,JPY, USD selected: three active curves). The chips
# CompareChip_{CODE} (one per displayed currency other than the source, ToggleButton) are the only way to enable or disable a
# curve. 5 favorites: beyond 4 active curves, the remaining chips are disabled and ChartCompareLimitText
# is shown. No clickable dot, no "+" chip and no remove button. ChartLow does not exist in Compare.
@{
  Id       = '03c-chart-compare'
  Title    = 'Chart: compare (chips, cap of 4 curves, exit)'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY,CHF,CAD', '--selected=USD', '--range=3m', '--compare=GBP,JPY')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ComparisonChart'; Timeout = 10; Note = 'comparison chart present' }
    @{ Do = 'wheel'; Id = 'ChartCompareToggle'; Clicks = -10; Note = 'page scrolled down: the chips sit below the chart (5 favorites)' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Note = 'simple chart hidden in Compare' }
    @{ Do = 'assert-absent'; Id = 'ChartLow'; Note = 'ChartLow absent in Compare' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'On' }

    # one chip per displayed currency, state = active curve
    @{ Do = 'assert-exists'; Id = 'CompareChip_USD'; Timeout = 5 }
    @{ Do = 'assert-exists'; Id = 'CompareChip_GBP' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_JPY' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_CHF' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_CAD' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_USD'; State = 'On'; Note = 'USD active (selection)' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_GBP'; State = 'On'; Note = 'GBP active' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'On'; Note = 'JPY active' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CHF'; State = 'Off'; Note = 'CHF inactive' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'Off'; Note = 'CAD inactive' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'True'; Note = '3 curves: CAD can be enabled' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareLimitText'; Note = 'limit message (5 currencies, 4 curves at most)' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'CompareChip_USD' }; B = @{ Id = 'CompareChip_GBP' }; Note = 'USD / GBP chips disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ComparisonChart' }; B = @{ Id = 'CompareChip_USD' }; Note = 'chart / chips disjoint' }
    @{ Do = 'shot'; Name = 'compare' }

    # toggle: removing then restoring a curve
    @{ Do = 'toggle'; Id = 'CompareChip_JPY'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'Off'; Timeout = 5; Note = 'JPY disabled' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChart' }
    @{ Do = 'toggle'; Id = 'CompareChip_JPY'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'On'; Timeout = 5; Note = 'JPY re-enabled' }

    # 4 active curves: the other chips are disabled
    @{ Do = 'toggle'; Id = 'CompareChip_CHF'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CHF'; State = 'On'; Timeout = 5; Note = 'CHF enabled (4 curves)' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'False'; Timeout = 5; Note = '4 curves: CAD disabled' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'Off'; Note = 'CAD stays inactive' }
    @{ Do = 'assert-text'; Id = 'CompareChip_GBP'; Prop = 'Enabled'; Equals = 'True'; Note = 'an active chip can still be disabled' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareLimitText' }
    @{ Do = 'shot'; Name = 'compare-4-curves' }

    # one is disabled: the 5th currency can be enabled again
    @{ Do = 'toggle'; Id = 'CompareChip_GBP'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_GBP'; State = 'Off'; Timeout = 5; Note = 'GBP disabled' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'True'; Timeout = 5; Note = 'CAD can be enabled again' }
    @{ Do = 'toggle'; Id = 'CompareChip_CAD'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'On'; Timeout = 5; Note = 'CAD enabled' }
    @{ Do = 'shot'; Name = 'compare-modified' }

    # the old controls no longer exist
    @{ Do = 'assert-absent'; Id = 'FavoriteCompareToggle_GBP'; Note = 'no more clickable dot' }
    @{ Do = 'assert-absent'; Id = 'ChartCompareAddButton'; Note = 'no more + chip' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChipRemove_2'; Note = 'no more remove button' }

    # leaving the mode
    @{ Do = 'toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 8; Note = 'simple chart back' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChart'; Timeout = 5 }
    @{ Do = 'assert-absent'; Id = 'CompareChip_USD'; Note = 'chips hidden outside Compare' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Timeout = 8; Note = 'statistics back' }
    @{ Do = 'shot'; Name = 'end' }
  )
}
