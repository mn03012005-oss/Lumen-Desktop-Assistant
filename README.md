# Lumen Desktop

Windows x64 floating desktop assistant prototype. Select a provider in **… → Workspace → Provider settings**, enter its API key, and describe a task in the floating bar. Review every proposed desktop action.

## Floating assistant

Lumen starts in a movable, always-on-top command bar. Use the **…** menu to open the workspace and provider settings. Press Enter or use the arrow to run a typed task. Use the microphone to record, then the check mark to transcribe a command for review. Recordings stop automatically after 30 seconds. The microphone is closed after recording.

The waveform indicates listening or working. Click proposals display a target marker before approval. Use **Stop**, Ctrl+Alt+F12, or press Esc twice quickly to stop a task. Moving the pointer while Lumen waits for a model response also stops the task. Ctrl+Alt+Space brings the floating bar forward when the global shortcut is available.

Voice recordings are sent to the selected provider after a consent prompt. OpenRouter Free chat uses a separately priced Whisper transcription endpoint for voice. Gemini and Groq may offer eligible free quotas. Check billing and privacy settings first.

The prototype takes a screenshot for each planning step. It does not stream continuous screen video or live speech. Action approval is required, and an already submitted model request may continue at the provider after a local stop.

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

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1` from this directory on 64-bit Windows with .NET Framework 4.x developer tools installed. The script compiles the app and runs offline validation and provider request/response tests.

Live provider calls require your own API key. Offline tests do not verify account access, model quality or live desktop actions.

## References

Design ideas were informed by [Jiwa](https://github.com/AryaBandhu/jiwa), [Freefall](https://github.com/walidboulanouar/freefall), and [OpenAI Skydive](https://openai.com/index/meet-skydive/). This is an independent implementation.
