# NVIDIA Image Generation API

## Overview

NVIDIA provides two approaches for image generation APIs:

### 1. OpenAI-Compatible Endpoint (Self-Hosted NIM)

For self-hosted NVIDIA NIM (NVIDIA Inference Microservice) deployments, the standard OpenAI-compatible `/v1/images/generations` endpoint is available.

**Base URL:** `https://integrate.api.nvidia.com/v1`
**Endpoint:** `POST /images/generations`

**Supported Models (per NVIDIA NIM Visual GenAI docs):**
| Model Name | Notes |
|---|---|
| `qwen-image` | Qwen-Image text-to-image |
| `qwen-image-2512` | Qwen-Image-2512 improved version |
| `flux.2-klein-4b` | FLUX.2-klein-4B |

**Sample Request:**
```http
POST https://integrate.api.nvidia.com/v1/images/generations
Authorization: Bearer nvapi-...
Content-Type: application/json

{
  "model": "qwen-image",
  "prompt": "a cat wearing a hat",
  "n": 1,
  "response_format": "b64_json"
}
```

**Response Format:**
```json
{
  "data": [
    {
      "b64_json": "...",
      "revised_prompt": "..."
    }
  ]
}
```

**Source:** https://docs.nvidia.com/nim/visual-genai/latest/api/openai-image-generation.html

### 2. Cloud API (Per-Model Endpoints via NVCF)

The NVIDIA cloud API catalog at https://docs.api.nvidia.com/nim/reference/visual-models-apis uses per-model endpoints, not the shared `/v1/images/generations` endpoint.

Each visual model has its own inference endpoint, typically using the NVCF (NVIDIA Cloud Functions) format:

```
POST https://api.nvcf.nvidia.com/v2/nvcf/pexec/functions/{function-id}
```

**Available Cloud Visual Models:**
- `black-forest-labs/flux.1-dev`
- `black-forest-labs/flux.1-schnell`
- `black-forest-labs/flux.2-klein-4b`
- `stabilityai/stable-diffusion-3-medium`
- `stabilityai/stable-diffusion-xl`
- `stabilityai/stable-video-diffusion`

These use a function-calling style API with `infer` actions, not the OpenAI-compatible format.

**Source:** https://docs.api.nvidia.com/nim/reference/visual-models-apis

## Current Implementation

GnarShredder uses the OpenAI-compatible endpoint approach (`{NvidiaBaseUrl}/images/generations`), which works with:
- Self-hosted NVIDIA NIM deployments
- The NVIDIA cloud API if it supports the `/v1/images/generations` endpoint for the selected model

For cloud-hosted visual models that use NVCF-style endpoints, users need to configure a custom `NvidiaImageGenBaseUrl` pointing to the specific model endpoint.

## Model Naming

Image generation model names in NVIDIA's catalog are typically un-prefixed (just `qwen-image`), unlike chat models which use vendor prefixes like `openai/gpt-oss-120b`.
