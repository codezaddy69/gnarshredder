namespace GnarShredder.Models.Core
{
    /// <summary>
    /// Strong‑typed configuration for the NVIDIA OpenAI‑compatible endpoint.
    /// Values are bound from appsettings.json, environment variables, or User‑Secrets.
    /// </summary>
    public class NvidiaSettings
    {
        /// <summary>
        /// API key used for authentication. Recommended to be supplied via the environment variable <c>NVIDIA_API_KEY</c> or User‑Secrets.
        /// </summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>
        /// Base URL for the NVIDIA endpoint. Defaults to the official integration URL.
        /// </summary>
        public string BaseUrl { get; set; } = "https://integrate.api.nvidia.com/v1";

        /// <summary>
        /// Model identifier to request. Default is the GPT‑OSS‑120B model.
        /// </summary>
        public string Model { get; set; } = "openai/gpt-oss-120b";
    }
}
