# Radio model format, version 1

A model file says what one radio model has and how it shows its state. To add a radio, add a file to [`Models/Files`](../src/RadioSimulator.Engine/Models/Files), and give it a drawing in [`Faceplate.razor`](../src/RadioSimulator.Ui/Radios/Faceplate.razor). The engine needs no changes.

Every rule has a `source`: `{ "manual": "<id from manuals>", "section": "<section and page>" }`. A file with a rule without a source doesn't load.

| Field | Value |
| --- | --- |
| `formatVersion` | `1` |
| `name` | The model's name |
| `manuals` | List of `id`, `title`, `link` |
| `display` | `widthPixels`, `heightPixels`. Leave it out for a model without a display |
| `controls` | List of `kind`: `volumeKnob`, `channelKnob`, `ptt`, `side1`, `side2`, `side3`, `emergency`, `p1`, `p2`, `menuKeys`, `keypad`, and an optional `label` with the name in the manual |
| `functions` | List of `function`: what its buttons can do. The names are in the [configuration format](configuration-format.md#buttons) |
| `limits` | `channels`, `zones` that the user can select, and `channelsPerZone`, each with a `count` |
| `bands` | List of `minMhz`, `maxMhz`, `lowPowerWatts`, `highPowerWatts`, `channelSpacingsKhz`. One radio works in one band |
| `passwordEntry` | `method`: `knobAndSideButtons` or `keypad` |
| `led` | List of `state`, `color` (`green`, `yellow`, `red`), `pattern` (`solid`, `blinking`, `doubleBlinking`). The states are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs) |
| `menu` | List of `item`, with an optional list of `items` inside it. Empty for a model without a menu. The names are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs), and an item without `items` must be one that the engine knows |
| `shortcuts` | Optional list of `shortcut`: `iconNumbers` (the main menu is a grid of icons that number keys open), `directChannelDial` (a number and Menu/OK select a channel) |
