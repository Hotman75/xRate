using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IFileDialogs"/> over the Windows App SDK pickers (<see cref="FileSavePicker"/>,
/// <see cref="FileOpenPicker"/>, namespace Microsoft.Windows.Storage.Pickers): they take the <c>WindowId</c> of the
/// owner window, no <c>InitializeWithWindow</c>. Text is written in UTF-8 with BOM (a BOM already at the start of
/// the content is not doubled) and read with BOM detection. UI thread only. Never throws.
/// </summary>
public sealed class FileDialogs : IFileDialogs
{
    /// <summary>Largest file read by <see cref="OpenTextAsync"/> (a settings backup is a few kilobytes).</summary>
    public const long MaxReadBytes = 1024 * 1024;

    private const char Bom = '﻿';
    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    private readonly Func<nint> _ownerHandle;

    /// <param name="ownerHandle">HWND of the window that owns the dialogs (main window), read at each call.</param>
    public FileDialogs(Func<nint> ownerHandle)
    {
        _ownerHandle = ownerHandle ?? throw new ArgumentNullException(nameof(ownerHandle));
    }

    public async Task<bool> SaveTextAsync(string name, string ext, string content)
    {
        try
        {
            if (!TryGetOwner(out var owner)) return false;
            string extension = NormalizeExtension(ext);

            var picker = new FileSavePicker(owner)
            {
                SuggestedFileName = StripExtension(name ?? string.Empty, extension),
                DefaultFileExtension = extension,
            };
            picker.FileTypeChoices.Add(Label(extension), [extension]);

            var result = await picker.PickSaveFileAsync();
            if (result is null || string.IsNullOrEmpty(result.Path)) return false;

            await File.WriteAllTextAsync(result.Path, WithoutBom(content ?? string.Empty), Utf8WithBom);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"FileDialogs: save failed ({ex.GetType().Name}: {ex.Message}).");
            return false;
        }
    }

    public async Task<string?> OpenTextAsync(string ext)
    {
        try
        {
            if (!TryGetOwner(out var owner)) return null;
            string extension = NormalizeExtension(ext);

            var picker = new FileOpenPicker(owner);
            picker.FileTypeFilter.Add(extension);

            var result = await picker.PickSingleFileAsync();
            if (result is null || string.IsNullOrEmpty(result.Path)) return null;

            var info = new FileInfo(result.Path);
            if (!info.Exists || info.Length > MaxReadBytes) return null;

            // Detects the BOM (UTF-8/UTF-16) and leaves it out of the string.
            return await File.ReadAllTextAsync(result.Path, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"FileDialogs: open failed ({ex.GetType().Name}: {ex.Message}).");
            return null;
        }
    }

    /// <summary>Content without its leading BOM (the encoding writes one).</summary>
    internal static string WithoutBom(string content) =>
        content.Length > 0 && content[0] == Bom ? content[1..] : content;

    /// <summary>".csv" for "csv", ".csv" or " .CSV "; ".txt" when empty.</summary>
    internal static string NormalizeExtension(string? ext)
    {
        string e = (ext ?? string.Empty).Trim();
        if (e.Length == 0) return ".txt";
        return e[0] == '.' ? e : "." + e;
    }

    /// <summary>Suggested name without <paramref name="extension"/> (the picker appends the chosen type).</summary>
    internal static string StripExtension(string name, string extension) =>
        name.EndsWith(extension, StringComparison.OrdinalIgnoreCase) && name.Length > extension.Length
            ? name[..^extension.Length]
            : name;

    /// <summary>Type name shown by the picker: "CSV", "JSON"…</summary>
    private static string Label(string extension) => extension.TrimStart('.').ToUpperInvariant();

    private bool TryGetOwner(out WindowId owner)
    {
        nint hwnd = _ownerHandle();
        owner = hwnd == 0 ? default : Win32Interop.GetWindowIdFromWindow(hwnd);
        return hwnd != 0;
    }
}
