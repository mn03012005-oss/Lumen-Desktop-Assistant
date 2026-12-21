# Lumen Desktop

Windows x64 desktop assistant prototype. Enter an OpenAI API key and a task, then review each proposed desktop action.

## Run

Download `Lumen.exe` from the release and open it on Windows with .NET Framework 4.8 installed. The executable is unsigned, so Windows may display a SmartScreen warning. Review the source before running it.

The API key is held in memory for the current session. Screen images are sent to OpenAI during task planning and API usage may incur charges. Close sensitive windows before starting. The Windows voice typing button uses the operating system's voice typing feature and may require setup in Windows settings.

Supported actions include primary-display clicks, text entry, selected shortcuts and opening Notepad, Calculator or Paint. Each action requires approval. Stop with the button or Ctrl+Alt+F12. Tasks are limited to 15 actions. Screen contents can change between approval and execution.

## Build and test

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1` from this directory on 64-bit Windows with .NET Framework 4.x installed. The script uses the Windows .NET Framework C# compiler and runs the built-in validation tests.

The prototype was tested for compilation, action validation, JSON serialization and window startup. The Run button and missing-key handling were checked through Windows UI automation. Live model calls and desktop actions require an API key and an interactive desktop and have not been end-to-end verified.

## References

Design ideas were informed by [Jiwa](https://github.com/AryaBandhu/jiwa), [Freefall](https://github.com/walidboulanouar/freefall), and [OpenAI Skydive](https://openai.com/index/meet-skydive/). This is an independent implementation.
