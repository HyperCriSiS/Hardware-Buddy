// SPDX-License-Identifier: MPL-2.0

using LanguageResources = LibreHardwareMonitor.Avalonia.Localization.Resources.Resources;

namespace LibreHardwareMonitor.Avalonia.Mvvm.ViewModels;

/// <summary>
/// Represents the health verdict of a drive: how it is rated and why.
/// </summary>
public sealed class SmartVerdictViewModel : IEquatable<SmartVerdictViewModel>
{
    /// <summary>
    /// Initializes the verdict.
    /// </summary>
    /// <param name="level">0 for good, 1 for caution, 2 for critical.</param>
    /// <param name="reasons">The reasons for a rating other than good, in plain words.</param>
    /// <param name="notes">Remarks that do not change the rating.</param>
    /// <param name="warned">What a warning about this verdict stands for. A new warning is raised when it changes.</param>
    public SmartVerdictViewModel(int level, IReadOnlyList<string> reasons, IReadOnlyList<string> notes, string warned)
    {
        Warned = warned;
        Level = level;
        Reasons = reasons;
        Lines = [.. reasons, .. notes];
    }

    /// <summary>
    /// Gets the rating: 0 for good, 1 for caution, 2 for critical.
    /// </summary>
    public int Level { get; }

    /// <summary>
    /// Gets the reasons for a rating other than good.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; }

    /// <summary>
    /// Gets what a warning about this verdict stands for.
    /// </summary>
    public string Warned { get; }

    /// <summary>
    /// Gets the reasons followed by the remarks, as they are shown.
    /// </summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>
    /// Gets the rating as a word.
    /// </summary>
    public string Title => Level switch
    {
        0 => LanguageResources.SmartVerdictGood,
        1 => LanguageResources.SmartVerdictCaution,
        _ => LanguageResources.SmartVerdictBad
    };

    /// <summary>
    /// Gets the color of the rating, readable on light and dark backgrounds.
    /// </summary>
    public string Color => Level switch
    {
        0 => "#2E9E4F",
        1 => "#D98E04",
        _ => "#D13438"
    };

    /// <inheritdoc />
    public bool Equals(SmartVerdictViewModel other) => other != null && Level == other.Level && Lines.SequenceEqual(other.Lines);

    /// <inheritdoc />
    public override bool Equals(object obj) => Equals(obj as SmartVerdictViewModel);

    /// <inheritdoc />
    public override int GetHashCode() => Level;
}
