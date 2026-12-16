# 00b-caption: the "Compact mode" button receives the mouse and the system caption buttons keep theirs, after the launch,
# after minimize + restore (the passthrough region used to stay over the close button) and after a resize.
@{
  Id       = '00b-caption'
  Title    = 'Title bar: compact button and close button clickable'
  Args     = @('--lang=en-US', '--theme=light', '--favorites=USD,GBP', '--selected=USD')
  Requires = @()
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'CompactModeButton'; Timeout = 10 }
    @{ Do = 'assert-caption-hole'; Id = 'CompactModeButton'; Note = 'after the launch' }
    @{ Do = 'minimize-restore' }
    @{ Do = 'assert-caption-hole'; Id = 'CompactModeButton'; Note = 'after minimize + restore' }
    @{ Do = 'resize'; Width = 560; Height = 744 }
    @{ Do = 'assert-caption-hole'; Id = 'CompactModeButton'; Note = 'after a resize' }
  )
}
