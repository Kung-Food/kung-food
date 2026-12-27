---
title: Use your own AI key
description: Run a household's AI features on your own account with Anthropic, OpenAI, Amazon Bedrock or an OpenAI-compatible service.
---

# Use your own AI key

A household can run its AI features on its own account with a model provider instead of the server's. The provider then bills you, and the server's monthly limits no longer apply to the household. Kung Food doesn't show what the calls cost; your provider does.

:::caution[Untested with real providers]

Household keys are tested against stand-ins, not yet against the real providers. [Open an issue](https://github.com/Kung-Food/kung-food/issues) if a provider refuses a key that should work.

:::

## Requirements

- You are an owner of the household.
- You have an API key with a provider, or the address of an OpenAI-compatible service.

A server with no model provider of its own also accepts household keys.

## What the key is used for

Every AI feature of the household:

- importing a recipe: filling what a page's data lacks and reading unclear ingredient lines;
- reading a recipe from a scan or a photo;
- reading your wishes for a week's plan;
- naming foods in photos of a shelf or a receipt;
- suggesting cookbook sections, tags and substitutes.

A [connected assistant](./connect.md) is billed to your own Claude or ChatGPT account and doesn't use this key.

## Providers

| Provider | What you enter | Model |
|---|---|---|
| Anthropic | API key, and a model name if you want another model | `claude-haiku-5-5` unless you name one |
| OpenAI | Model name, API key | The one you name |
| Amazon Bedrock | Region, a Bedrock API key (not an AWS access key pair), and a model name if you want another model | `global.anthropic.claude-haiku-5-5` unless you name one |
| Another service (OpenAI-compatible) | Address, model name, and an API key if the service needs one | The one you name |

For Bedrock, name an inference profile ID such as `global.anthropic.claude-sonnet-5-6`. Most regions refuse a Claude model ID without its `global.` or regional prefix.

A model you name has to support structured output, and image input to read photos. PDF files are never sent to an OpenAI-compatible service, so it can't read scanned PDFs.

## Adding a key

1. Open **Account** and select **AI key**.
2. Choose the provider, fill in its fields and select **Save**.

![The AI key panel before a key is added](@site/screenshots/619-ai-key/form-desktop.webp)

## Testing a key

**Test** asks the provider one short question with the saved key, which it may charge for. It doesn't check that the model can read photos.

![A saved key that passed its test](@site/screenshots/619-ai-key/tested-desktop.webp)

## Replacing or removing a key

**Replace** keeps every field but the key, which you type again. The saved key is never shown. If another service stops needing a key, remove it and add it again.

**Remove** deletes it. The household then goes back to the server's AI, if it has any, and its limits.

## When a key stops working

If the provider refuses the key, the account is out of credit, or the model or address can't be used, AI features stop and say why. They don't fall back to the server's key. Replace the key, or remove it.

**Needs saving again** means the server can no longer open the key. Save it again.

## Address rules

The address of an OpenAI-compatible service must be a public `https` address, with no user name, password, query or fragment. A service on the server's own network, such as a local Ollama, is refused. The server's operator can [configure it as the server's provider](./configuration/index.md#example-choose-a-model-provider) instead.

## Storage of keys

Keys are encrypted at rest with a key derived from [`DataProtection:KeySecret`](./configuration/reference.md#dataprotection). Changing that setting means every household has to save its key again.
