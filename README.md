# Lumen Desktop

Windows x64 floating desktop assistant prototype. Select a provider in **… → Workspace → Provider settings**, enter its API key, and describe a task in the floating bar. Review every proposed desktop action.

## Floating assistant

Lumen starts in a movable, always-on-top command bar. Use **… → Workspace → Provider settings** to configure a provider. Press Enter or use the arrow to run a typed task.

## Gemini Live

Select Gemini, enter a Google AI Studio API key, then choose **… → Start Gemini Live** or click the microphone. Confirm the screen and microphone disclosure to begin. Live mode uses `gemini-live-1` and streams microphone PCM and primary-display JPEG frames to Google. Spoken replies play through the default output device. Use headphones to reduce feedback.

Speak to interrupt a reply. Click the microphone to mute or unmute, use the stop icon or Ctrl+Alt+F12 to end the session, and choose **… → Type a live command** to send text. The model can propose desktop actions for approval or highlight a target when asked for guidance. Screen frames pause during approval and guidance. Opening the workspace ends the live session.

Live availability, quotas and charges depend on the Google project. The bar is excluded from capture using Windows display affinity. Live mode refuses to start if that setting fails. It uses turn-based Gemini Live with barge-in and does not use the separate Duplex Interactions API. Close sensitive windows before starting.

## Command mode

Other providers use the existing screenshot-per-step command mode. Their microphone button records up to 30 seconds for transcription and review. OpenRouter Free chat uses a separately priced Whisper transcription endpoint for voice.

The waveform indicates listening or working. Click proposals display a target marker before approval. Use **Stop**, Ctrl+Alt+F12, or press Esc twice quickly to stop a task. Moving the pointer while Lumen waits for a model response also stops the task. Ctrl+Alt+Space brings the floating bar forward when the global shortcut is available.

Voice and screen data are sent only after the relevant consent prompt. Gemini and Groq may offer eligible free quotas. Check billing and privacy settings first.

Action approval is required. An already submitted model request may continue at the provider after a local stop. Live capture is sampled at approximately one frame per second.

## Providers

| Provider | Default vision model | Access |
| --- | --- | --- |
| OpenRouter Free | `openrouter/free` | Free model router, subject to quotas and availability |
| Gemini | `gemini-2.5-flash` | Google offers a limited free tier for eligible models and projects |
| Groq | `qwen/qwen3.8-27b` | Fast vision inference, subject to account limits and model availability |
| OpenAI | `gpt-4.1-mini` | API billing may apply |

Create keys at [OpenRouter](https://openrouter.ai/keys), [Google AI Studio](https://aistudio.google.com/api-keys), [Groq](https://console.groq.com/keys), or [OpenAI](https://platform.openai.com/api-keys). Model IDs are editable. Choose a model that accepts images and returns JSON. OpenRouter Free accepts only `openrouter/free` or a model ID ending in `:free`. Its router may select a different free model on each request.

Free tiers can have tight rate limits, change over time, and have different data policies. Check your provider's billing and privacy settings before use. No provider is automatically substituted. API keys remain in memory for the current session and are cleared when switching providers.

## Run

Download `Lumen.exe` from the release and open it on Windows with .NET Framework 4.8. The executable is unsigned, so Windows may show a SmartScreen warning. Review the source before running it.

Screenshots of the primary display are sent to the selected provider during planning. OpenRouter may route them to an upstream model provider. Close sensitive windows first. Voice recording requires Windows microphone access.

Supported actions include primary-display clicks, text entry, selected shortcuts and opening Notepad, Calculator or Paint. Stop with the button or Ctrl+Alt+F12. Tasks are limited to 15 actions. Screen contents can change between approval and execution.

## Build and test

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1` from this directory on 64-bit Windows with .NET Framework 4.x developer tools installed. The script compiles the app and runs offline validation, provider adapter and live protocol tests.

Live provider calls require your own API key. Offline tests do not verify account access, model quality or live desktop actions.

## References

Design ideas were informed by [Jiwa](https://github.com/AryaBandhu/jiwa), [Freefall](https://github.com/walidboulanouar/freefall), and [OpenAI Skydive](https://openai.com/index/meet-skydive/). This is an independent implementation.
