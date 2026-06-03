using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;

namespace GnarShredder.Services.Metadata;

/// <summary>
/// Central service for loading model information (both header list and full model details).
/// Provides a unified timeout, caching, and fallback to known free models.
/// </summary>
public interface IModelLoader
{
    /// <summary>
    /// Loads the short list of model IDs used for the header combo box.
    /// </summary>
    /// <param name="forceFree">If true, skips remote API calls and returns only the known free IDs.</param>
    /// <param name="cancellationToken">Cancellation token (timeout applied internally).</param>
    /// <returns>List of model IDs.</returns>
    Task<IReadOnlyList<string>> LoadHeaderModelsAsync(bool forceFree, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the full model metadata for the Models tab.
    /// </summary>
    /// <param name="forceFree">If true, returns only the known free models.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of ModelInfo objects.</returns>
    Task<IReadOnlyList<ModelInfo>> LoadDetailModelsAsync(bool forceFree, CancellationToken cancellationToken = default);
}
