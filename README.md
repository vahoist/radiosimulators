# Radio Simulator

A training tool for learning how two-way radios look and behave. It runs in the browser.

This is an independent project. It is not affiliated with, endorsed by or sponsored by Motorola Solutions or Hytera Communications.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/RadioSimulator.App
```

Then open http://localhost:5007. To run the tests, use `dotnet test`.

## Languages

The interface is in Ukrainian, English and Russian. Every text is in `src/RadioSimulator.Ui/Resources`, with one `InterfaceTexts` file per language. English is the file without a language code.

To add a language, add `InterfaceTexts.<code>.resx` and list the code in `InterfaceLanguages.cs`. A test fails if a text is missing in any language.

These files are only for the interface. Texts that a radio shows or speaks follow the radio's own language setting, so they don't belong here.

## Radio configurations

A configuration file holds the settings of one radio. See [the format](docs/configuration-format.md) and the [samples](src/RadioSimulator.Engine/Configuration/Samples).

## Exercises

The page "Exercises" has ready-made exercises and an editor for own ones. An exercise is a lab file with a task, steps and checks. Each one has a GUID. The lab runs one exercise at a time, and the user’s own lab comes back after it. The button “Check the exercise” says whether the student has passed. An author can forbid editing: then the exercise is saved as two files, one for students and one that can still be edited. See [the format](docs/lab-format.md#exercise).

## FAQ

The page "FAQ" explains how the simulator decides. Its questions are in [faq.json](src/RadioSimulator.Ui/Faq/faq.json), in every interface language. **Update it in the same pull request when a function is added, changed or removed.**

## Programming window

The fields of the programming window come from data files: [one for Motorola radios](src/RadioSimulator.Engine/Programming/radio-form.json), [one for Hytera radios](src/RadioSimulator.Engine/Programming/hytera-radio-form.json) and [one for the repeater](src/RadioSimulator.Engine/Programming/repeater-form.json). Their help is in [help.json](src/RadioSimulator.Ui/Programming/help.json), in every interface language. The help is written in our own words: the text of the Motorola help must not be copied.

## Voice message

The voice in a call is a recording. See [how the recordings were made](docs/voice-recordings.md).

## Radio models

Each radio model is a data file. See [the format](docs/model-format.md).

## Reports and contributions

See [how to help](CONTRIBUTING.md). The About page links to the GitHub issue forms in [.github/ISSUE_TEMPLATE](.github/ISSUE_TEMPLATE), which exist in every interface language. A new radio model must be added to the list in each "Report a mistake" form. A test fails if one is missing.

## Publishing

Every push to `main` is tested and published to GitHub Pages at https://radiosimulators.vhst.win. The app also works offline after the first visit, and can be installed from the browser. When there is internet, it downloads a new version in the background and asks before it switches to it. The browser allows this only on the `https` address.

Every build has its own version, such as `0.1.57`, at the bottom of each page, with a link to its commit. The last part is the number of the workflow run. A repeated run adds its attempt: `0.1.57.2`. A local build shows `0.1.0-local`.

## Projects

| Folder | What it holds |
| --- | --- |
| `src/RadioSimulator.Engine` | Radio behaviour. No user interface code. |
| `src/RadioSimulator.Ui` | Screens, as a Razor class library that other apps can reuse. |
| `src/RadioSimulator.App` | The Blazor WebAssembly app that starts the screens in a browser. |
| `tests/RadioSimulator.Engine.Tests` | Tests for the engine. |
| `tests/RadioSimulator.Ui.Tests` | Tests for the screens. |

## License

[MIT](LICENSE)
