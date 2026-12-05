using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Helpers;

/// <summary>
/// Shows an element's tooltip only while the pointer is over it.
/// WinUI also opens tooltips when the element receives keyboard or programmatic focus, which happens
/// whenever the window is reactivated and focus is restored to the last focused button: the tooltip then
/// pops up "for nothing". The accessible name and accelerator key stay available to assistive technologies.
/// Call after InitializeComponent, once x:Uid has applied the localized tooltip text.
/// </summary>
internal static class PointerOnlyToolTip
{
    public static void Attach(FrameworkElement owner)
    {
        object? content = ToolTipService.GetToolTip(owner);
        if (content is null) return;

        var tip = content as ToolTip ?? new ToolTip { Content = content };
        if (!ReferenceEquals(tip, content)) ToolTipService.SetToolTip(owner, tip);

        bool pointerOver = false;
        owner.PointerEntered += (_, _) => pointerOver = true;
        owner.PointerExited += (_, _) => pointerOver = false;
        owner.PointerCanceled += (_, _) => pointerOver = false;
        owner.PointerCaptureLost += (_, _) => pointerOver = false;
        tip.Opened += (_, _) =>
        {
            if (!pointerOver) tip.IsOpen = false;
        };
    }
}
