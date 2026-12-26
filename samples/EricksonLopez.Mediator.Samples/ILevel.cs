// Copyright © Erickson Lopez. MIT License.
using System.Threading.Tasks;

namespace Sample;

/// <summary>
/// Represents an executable showcase level in the reference demonstration suite.
/// </summary>
public interface ILevel
{
    /// <summary>
    /// Gets the zero-based level number.
    /// </summary>
    int LevelNumber { get; }

    /// <summary>
    /// Gets the human-readable title of the showcase level.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Executes the showcase level asynchronously.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task RunAsync();
}
