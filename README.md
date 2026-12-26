# Radio Simulator

A training tool for learning how two-way radios look and behave. It runs in the browser.

This is an independent project. It is not affiliated with, endorsed by or sponsored by Motorola Solutions.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/RadioSimulator.App
```

Then open http://localhost:5007. To run the tests, use `dotnet test`.

## Publishing

Every push to `main` is tested and published to GitHub Pages at https://vhstdomain.pp.ua. The app also works offline after the first visit.

## Projects

| Folder | What it holds |
| --- | --- |
| `src/RadioSimulator.Engine` | Radio behaviour. No user interface code. |
| `src/RadioSimulator.Ui` | Screens, as a Razor class library that other apps can reuse. |
| `src/RadioSimulator.App` | The Blazor WebAssembly app that starts the screens in a browser. |
| `tests/RadioSimulator.Engine.Tests` | Tests for the engine. |

## License

[MIT](LICENSE)
