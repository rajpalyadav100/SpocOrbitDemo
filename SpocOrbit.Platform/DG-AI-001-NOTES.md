# DG-AI-001 — Multiple AI providers for content generation

## What changed
- All AI features (Content, Strategy, Competitor, Performance, Agent, Recommendation) already went through one seam, `IRecommendationAiClient`.
  Its single-endpoint implementation (`HttpRecommendationAiClient`) is replaced by `Infrastructure/ExternalServices/Ai/AiProviderRouter`.
- Providers are configured in the new `AiProviders` section (`Application/Configuration/AiProvidersOptions.cs`):
  - `Kind: OpenAiCompatible` — OpenAI, Gemini, Grok (xAI), DeepSeek, Groq, Mistral, OpenRouter, Ollama (`OpenAiCompatibleChatProvider`).
  - `Kind: Anthropic` — Claude via the official `Anthropic` NuGet SDK (`AnthropicChatProvider`). No temperature is sent (current Claude models
    reject it); server-side refusal fallback is on for models that support it; refusals and max_tokens truncation return `AiFailure.Unavailable`.
- Selection order: request model `"provider:model"` → `Routes[feature]` → `DefaultProvider`. On Timeout/RateLimited/Unavailable the router
  tries `FallbackProviders` in order.
- `RecommendationAiRequest` gained an optional trailing `Feature` parameter (source-compatible; existing callers unchanged).
- `AvailableModels`: default provider's models stay bare (settings saved before this ticket stay valid); other providers are `provider:model`.

## Backward compatibility
- If no provider in `AiProviders` is enabled, the legacy `SeoAi` endpoint (+ `RecommendationAi:AllowedModels`) is used as provider `default`.
- `HttpSeoCopyAssistant` (DG-SEO-002 copy suggestions) now also goes through the router (route `SeoCopy`); it no longer calls `SeoAi` directly.
  `ISeoCopyAssistant` gained a default member `IsConfigured` (true when any provider is enabled); `SeoService` gates on it instead of `SeoAi:Enabled`.
- No schema change. Additive API changes only (below).

## Content generation: choose the AI model (additive API)
- `GET /api/v1/websites/{websiteId}/off-page/content/ai-models` → `{ enabled, models: ["gemini-flash-latest", "claude:claude-opus-5-5", ...] }` (OrgMember).
- `POST .../assets/{assetId}/generate` accepts optional `model` (one of the listed ids; empty = configured `Content` route). Unknown model → 422 `model`,
  checked before any AI call or credit charge.
- Frontend (`SpocOrbit-web`): `types/content.ts` (`GenerateInput.model?`, `AiModels`), `api/contentApi.ts` (`listAiModels`), and the
  `GenerateDialog` AI Model dropdown is now enabled ("Default (configured)" + configured models, labelled e.g. "Claude · claude-opus-5-5").
- Pre-existing, unrelated FE test failures seen while verifying: OffPageSeoPage, Campaigns, Competitor tab-navigation assertions.

## Secrets
API keys only via user-secrets / env: `AiProviders__Providers__<name>__ApiKey`. Never in appsettings.

## Noted, not fixed (out of scope)
- `appsettings.Development.json` contains a real-looking Gemini API key under `SeoAi:ApiKey` — rotate it and move it to user-secrets.
