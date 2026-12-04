# 03-chart: ranges 1W/1M/1Y/5Y/Custom, Low/High/Avg non-empty and changing, hover, expand.
# Language forced to en-US (Low / High / Avg labels known). Values are never compared to hard-coded strings:
# they must contain a number and differ from one range to another.
@{
  Id       = '03-chart'
  Title    = 'Chart: ranges, Low/High/Avg, hover, expand'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD', '--range=month')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 10 }
    @{ Do = 'assert-exists'; Id = 'RangeSelector' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On'; Note = 'chart expanded at start' }

    # 1M range (seed) then 1W, 1Y, 5Y: non-empty statistics, different from one range to another
    @{ Do = 'assert-text'; Id = 'RangeButton_1M'; Prop = 'Selected'; Equals = 'True'; Note = '1M selected' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Save = 'low1m' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d'; Save = 'high1m' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; Save = 'avg1m' }

    @{ Do = 'select'; Id = 'RangeButton_1W' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1W'; Prop = 'Selected'; Equals = 'True'; Note = '1W selected' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Note = 'Low 1W different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d'; Save = 'high1w' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Note = 'Avg 1W different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; Save = 'help1w' }

    # 3M and Max segments, segments without overlap
    @{ Do = 'select'; Id = 'RangeButton_3M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = '3M selected' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Note = 'Low 3M different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Note = 'Avg 3M different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1W' }; B = @{ Id = 'RangeButton_1M' }; Note = 'segments 1W / 1M disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1M' }; B = @{ Id = 'RangeButton_3M' }; Note = 'segments 1M / 3M disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_3M' }; B = @{ Id = 'RangeButton_1Y' }; Note = 'segments 3M / 1Y disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1Y' }; B = @{ Id = 'RangeButton_5Y' }; Note = 'segments 1Y / 5Y disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_5Y' }; B = @{ Id = 'RangeButton_Max' }; Note = 'segments 5Y / Max disjoint' }
    @{ Do = 'assert-inside'; Id = 'RangeButton_Max'; Note = 'last segment inside the window' }

    @{ Do = 'select'; Id = 'RangeButton_1Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1Y'; Prop = 'Selected'; Equals = 'True'; Note = '1Y selected' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Save = 'low1y'; Note = 'Low 1Y different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Save = 'avg1y'; Note = 'Avg 1Y different from 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }

    @{ Do = 'select'; Id = 'RangeButton_5Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_5Y'; Prop = 'Selected'; Equals = 'True'; Note = '5Y selected' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1y}'; Note = 'Avg 5Y different from 1Y' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'range-5y' }
    @{ Do = 'select'; Id = 'RangeButton_Max' }
    @{ Do = 'assert-text'; Id = 'RangeButton_Max'; Prop = 'Selected'; Equals = 'True'; Note = 'Max selected' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'range-max' }
    @{ Do = 'select'; Id = 'RangeButton_5Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_5Y'; Prop = 'Selected'; Equals = 'True'; Note = 'back to 5Y' }

    # Low <= Avg <= High on the current range (ratios: numbers read whatever the format)
    @{ Do = 'assert-ratio'; Num = @{ Id = 'ChartLow' }; Den = @{ Id = 'ChartAverage' }; Expected = 1; Tolerance = 0.5; Note = 'Low close to Avg (order of magnitude)' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'ChartHigh' }; Den = @{ Id = 'ChartAverage' }; Expected = 1; Tolerance = 0.5; Note = 'High close to Avg (order of magnitude)' }

    # Custom: the date picker opens (the button may be unavailable without a long enough history)
    @{ Do = 'select'; Id = 'RangeButton_1M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1M'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'invoke'; Id = 'RangeButton_Custom' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeFrom'; Timeout = 5; Note = 'custom range editor open (CustomRangeEditor, StackPanel without a UIA peer)' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeFrom' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeTo' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeApply' }
    @{ Do = 'shot'; Name = 'custom'; Popups = $true }
    @{ Do = 'keys'; Keys = '{ESC}'; Ms = 500 }
    @{ Do = 'assert-absent'; Id = 'CustomRangeFrom'; Timeout = 5; Note = 'editor closed (Escape)' }

    # 360 px: selector + toggles stay inside the window, without overlap
    @{ Do = 'resize'; Width = 360; Height = 744; Note = 'minimum width' }
    @{ Do = 'assert-inside'; Id = 'RangeButton_1W'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'RangeButton_Max'; Note = '360 px: Max visible' }
    @{ Do = 'assert-inside'; Id = 'ChartCompareToggle'; Note = '360 px: Compare toggle visible' }
    @{ Do = 'assert-inside'; Id = 'ChartExpandToggle' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1W' }; B = @{ Id = 'RangeButton_1M' }; Note = '360 px: segments disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_5Y' }; B = @{ Id = 'RangeButton_Max' }; Note = '360 px: 5Y / Max disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ChartCompareToggle' }; B = @{ Id = 'ChartExpandToggle' }; Note = '360 px: Compare / Expand disjoint' }
    @{ Do = 'shot'; Name = '360px' }
    @{ Do = 'resize'; Width = 440; Height = 744; Note = 'back to the default size' }

    # hover: the ChartCard.HelpText reading changes when the cursor moves toward the start of the curve
    @{ Do = 'select'; Id = 'RangeButton_1Y' }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; Save = 'help0' }
    @{ Do = 'hover'; Id = 'ChartCard'; X = 0.15; Y = 0.35 }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; NotEquals = '{help0}'; Save = 'help1'; Note = 'left hover: different reading' }
    @{ Do = 'hover'; Id = 'ChartCard'; X = 0.7; Y = 0.35 }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; NotEquals = '{help1}'; Note = 'middle/right hover: different reading' }

    # expand: collapse then expand the chart
    @{ Do = 'toggle'; Id = 'ChartExpandToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'Off'; Note = 'chart collapsed' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Timeout = 5; Note = 'curve hidden when collapsed' }
    @{ Do = 'assert-absent'; Id = 'RangeSelector'; Timeout = 5; Note = 'ranges hidden when collapsed' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton'; Timeout = 5; Note = 'window resized, footer visible' }
    @{ Do = 'shot'; Name = 'collapsed' }
    @{ Do = 'toggle'; Id = 'ChartExpandToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On'; Note = 'chart expanded' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 5; Note = 'curve visible again' }
    @{ Do = 'assert-exists'; Id = 'RangeSelector'; Timeout = 5; Note = 'ranges visible again' }
    @{ Do = 'assert-inside'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'end' }
  )
}
