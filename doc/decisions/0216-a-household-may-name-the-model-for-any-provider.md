# 0216: A household may name the model for any provider

Date: 2026-12-27. Area: models, web app. Status: accepted. Changes point 2 of [ADR 0199](0199-asking-with-a-households-own-key.md).

## Context

A household with its own key named the model for OpenAI and OpenAI-compatible services only. Anthropic and Bedrock always got the built-in one, though the household pays for the calls and may want a stronger model.

## Decision

1. **Anthropic and Bedrock take a model name too, and it is optional.** With none, the built-in route answers, so keys saved before this keep working and follow the built-in route when it changes. The form names the built-in model as the suggestion.
2. **A named model costs $0 on record**, as for OpenAI: this server does not know its price, and the call is outside every limit ([ADR 0203](0203-own-key-calls-are-outside-the-budget.md)).
3. **A model named on Bedrock is asked for its answer with Bedrock's own structured output**, not the adapter's default of a forced tool, which Claude Opus and Sonnet from 5.5 on refuse. The built-in model keeps the forced tool, the one way tried against real Bedrock.
4. **A model the provider does not know is `not-found`**, so the household is told the model cannot be used. With no model named it stays "unavailable", because nothing the household saved is wrong.
5. **The name is not checked when it is saved.** **Test** does that ([ADR 0206](0206-testing-a-households-own-key.md)).

## Consequences

1. A Bedrock model without structured output, such as Amazon Titan, cannot be used.
2. The form holds its own copy of the suggested names, so they change with `ModelRouting.cs`.
3. Not tried: a named model with a real Anthropic or Bedrock key.
