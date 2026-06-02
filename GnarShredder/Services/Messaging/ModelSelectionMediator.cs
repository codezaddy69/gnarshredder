using System;
using GnarShredder.Models.Core;

namespace GnarShredder.Services.Messaging;

/// <summary>
/// Mediator for model selection events across the application.
/// Implements observer pattern for decoupled communication between systems.
/// </summary>
public sealed class ModelSelectionMediator
{
    private static readonly Lazy<ModelSelectionMediator> _instance = new(() => new ModelSelectionMediator());
    
    /// <summary>
    /// Gets the singleton instance.
    /// </summary>
    public static ModelSelectionMediator Instance => _instance.Value;

    /// <summary>
    /// Event raised when a model is selected.
    /// </summary>
    public event EventHandler<ModelSelectedEventArgs>? ModelSelected;

    /// <summary>
    /// Event raised when a model's favorite status is toggled.
    /// </summary>
    public event EventHandler<ModelFavoriteToggledEventArgs>? FavoriteToggled;

    /// <summary>
    /// Event raised when model usage is tracked.
    /// </summary>
    public event EventHandler<UsageTrackedEventArgs>? UsageTracked;

    /// <summary>
    /// Event raised when models need to be refreshed.
    /// </summary>
    public event EventHandler? ModelsRefreshRequested;

    private ModelSelectionMediator()
    {
    }

    /// <summary>
    /// Notifies that a model has been selected.
    /// </summary>
    /// <param name="modelId">The selected model's ID</param>
    public void SelectModel(string modelId)
    {
        ModelSelected?.Invoke(this, new ModelSelectedEventArgs(modelId));
    }

    /// <summary>
    /// Notifies that a model's favorite status has changed.
    /// </summary>
    /// <param name="modelId">The model ID</param>
    /// <param name="isFavorite">New favorite status</param>
    public void ToggleFavorite(string modelId, bool isFavorite)
    {
        FavoriteToggled?.Invoke(this, new ModelFavoriteToggledEventArgs(modelId, isFavorite));
    }

    /// <summary>
    /// Notifies that model usage has occurred.
    /// </summary>
    /// <param name="modelId">The model ID</param>
    /// <param name="tokensUsed">Number of tokens used</param>
    public void TrackUsage(string modelId, int tokensUsed)
    {
        UsageTracked?.Invoke(this, new UsageTrackedEventArgs(modelId, tokensUsed));
    }

    /// <summary>
    /// Requests a refresh of the model list.
    /// </summary>
    public void RequestRefresh()
    {
        ModelsRefreshRequested?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Event args for model selection events.
/// </summary>
public class ModelSelectedEventArgs : EventArgs
{
    public string ModelId { get; }

    public ModelSelectedEventArgs(string modelId)
    {
        ModelId = modelId;
    }
}

/// <summary>
/// Event args for favorite toggle events.
/// </summary>
public class ModelFavoriteToggledEventArgs : EventArgs
{
    public string ModelId { get; }
    public bool IsFavorite { get; }

    public ModelFavoriteToggledEventArgs(string modelId, bool isFavorite)
    {
        ModelId = modelId;
        IsFavorite = isFavorite;
    }
}

/// <summary>
/// Event args for usage tracking events.
/// </summary>
public class UsageTrackedEventArgs : EventArgs
{
    public string ModelId { get; }
    public int TokensUsed { get; }
    public DateTime Timestamp { get; }

    public UsageTrackedEventArgs(string modelId, int tokensUsed)
    {
        ModelId = modelId;
        TokensUsed = tokensUsed;
        Timestamp = DateTime.UtcNow;
    }
}