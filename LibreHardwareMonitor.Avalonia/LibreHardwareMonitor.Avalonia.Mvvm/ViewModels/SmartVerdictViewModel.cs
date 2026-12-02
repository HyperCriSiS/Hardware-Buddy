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
    /// <param name="reasons">The reasons in plain words, followed by notes that do not change the rating.</param>
    public SmartVerdictViewModel(int level, IReadOnlyList<string> reasons)
    {
        Level = level;
        Reasons = reasons;
    }

    /// <summary>
    /// Gets the rating: 0 for good, 1 for caution, 2 for critical.
    /// </summary>
    public int Level { get; }

    /// <summary>
    /// Gets the reasons for the rating.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; }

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
    public bool Equals(SmartVerdictViewModel other) => other != null && Level == other.Level && Reasons.SequenceEqual(other.Reasons);

    /// <inheritdoc />
    public override bool Equals(object obj) => Equals(obj as SmartVerdictViewModel);

    /// <inheritdoc />
    public override int GetHashCode() => Level;
}
