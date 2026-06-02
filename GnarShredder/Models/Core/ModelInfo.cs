namespace GnarShredder.Models.Core;

/// <summary>
/// Represents an enriched model with comprehensive metadata for display in the Models tab.
/// Implemented as a record for immutability, fast equality, and built-in JSON serialization.
/// </summary>
/// <param name="Id">Unique model identifier (e.g., "meta/llama-3.1-70b-instruct")</param>
/// <param name="DisplayName">Human-friendly name for display</param>
/// <param name="Owner">Owner/provider (e.g., "meta", "google", "nvidia")</param>
/// <param name="Description">Brief description of the model</param>
/// <param name="CreatedAt">Date when model was added to the API</param>
/// <param name="ModelFamily">Family grouping (e.g., "Llama", "Gemma", "Mistral")</param>
/// <param name="Modality">Input modality: Text, Image, Audio, Video, Multimodal</param>
/// <param name="ContextLength">Maximum context window in tokens</param>
/// <param name="MaxOutputTokens">Maximum output tokens</param>
/// <param name="IsFree">Whether model is on free tier</param>
/// <param name="PricingTier">Pricing category: Free, Standard, Premium</param>
/// <param name="SupportsTools">Whether model supports function calling</param>
/// <param name="SupportsVision">Whether model supports vision/multimodal</param>
/// <param name="Tags">Categorization tags</param>
/// <param name="IsFavorite">User's favorite marking</param>
/// <param name="LastUsed">Timestamp of last usage</param>
/// <param name="UsageCount">Number of times user has used this model</param>
public record ModelInfo(
    string Id,
    string DisplayName,
    string Owner,
    string Description,
    DateTime CreatedAt,
    string ModelFamily,
    string Modality,
    int ContextLength,
    int MaxOutputTokens,
    bool IsFree,
    string PricingTier,
    bool SupportsTools,
    bool SupportsVision,
    string[] Tags,
    bool IsFavorite,
    DateTime? LastUsed,
    int UsageCount
)
{
    /// <summary>
    /// Formats context length for display (e.g., "128K" instead of "128000")
    /// </summary>
    public string ContextDisplay => ContextLength >= 1000 
        ? $"{ContextLength / 1000}K" 
        : ContextLength.ToString();

    /// <summary>
    /// Formats max output for display
    /// </summary>
    public string MaxOutputDisplay => MaxOutputTokens >= 1000 
        ? $"{MaxOutputTokens / 1000}K" 
        : MaxOutputTokens.ToString();

    /// <summary>
    /// Returns a brief summary for tooltips
    /// </summary>
    public string TooltipSummary => $"{DisplayName} ({Owner}) - {ContextDisplay} context, {Modality}";

    /// <summary>
    /// Determines if model matches search text
    /// </summary>
    public bool MatchesSearch(string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText)) return true;
        
        var search = searchText.ToLowerInvariant();
        return Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               Owner.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               Description.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               ModelFamily.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               Tags.Any(t => t.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Creates a copy with updated favorite status
    /// </summary>
    public ModelInfo WithFavorite(bool favorite) => this with { IsFavorite = favorite };

    /// <summary>
    /// Creates a copy with updated usage tracking
    /// </summary>
    public ModelInfo WithUsage(DateTime usedAt) => this with 
    { 
        LastUsed = usedAt, 
        UsageCount = UsageCount + 1 
    };
}