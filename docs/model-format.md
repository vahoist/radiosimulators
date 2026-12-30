# Radio model format, version 1

A model file says what one radio model has and how it shows its state. To add a radio, add a file to [`Models/Files`](../src/RadioSimulator.Engine/Models/Files), and give it a drawing in [`Faceplate.razor`](../src/RadioSimulator.Ui/Radios/Faceplate.razor). The engine needs no changes.

Every rule has a `source`: `{ "manual": "<id from manuals>", "section": "<section and page>" }`. A file with a rule without a source doesn't load.

| Field | Value |
| --- | --- |
| `formatVersion` | `1` |
| `name` | The model's name |
| `maker` | `motorola` or `hytera` |
| `manuals` | List of `id`, `title`, `link` |
| `display` | `widthPixels` and `heightPixels`, or only `diagonalInches` when the maker doesn't publish the pixels. Leave it out for a model without a display |
| `controls` | List of `kind`: `volumeKnob`, `channelKnob`, `smartKnob` (the volume, and the channels after a press or a hold), `ptt`, `side1`, `side2`, `side3`, `emergency`, `p1`, `p2`, `p3`, `p4`, `p5` (also Answer), `p6` (also End: it closes the menu), `power` (only switches the radio), `menuKeys`, `channelKeys` (Up and Down also change the channel), `endKey` (End or Home, back to the home screen), `up` and `down` (menu keys that can also be programmed), `keypad`, and an optional `label` with the name in the manual |
| `functions` | List of `function`: what its buttons can do. The names are in the [configuration format](configuration-format.md#buttons) |
| `limits` | `channels`, `zones` that the user can select, and `channelsPerZone`, each with a `count` |
| `bands` | List of `minMhz`, `maxMhz`, `lowPowerWatts`, `highPowerWatts`, `channelSpacingsKhz`. One radio works in one band |
| `powerKey` | `control`: the key that switches the radio on and off when it is held. With `switchesOn` or `switchesOff`: `shortPress`, a press is enough for that. Leave it out when the volume knob does that |
| `smartKnob` | `channelsAfter`: `press` (the knob changes channels for 5 seconds, or until the next press) or `hold` (the knob offers channels, and a press selects one). The default is `press` |
| `passwordEntry` | `method`: `knobAndSideButtons` or `keypad`. `afterWrongPasswords`: `wait` (the radio unlocks after 15 minutes) or `reprogram` (only new settings unlock it). Leave it out for a model without a password |
| `parameters` | Technical data for the user to read: list of `parameter` and `values`. The names and units are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs) |
| `led` | List of `state`, `color` (`green`, `yellow`, `orange`, `red`), `pattern` (`solid`, `blinking`, `slowBlinking`, `fastBlinking`, `doubleBlinking`). The states are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs) |
| `charger` | Optional list of `state`, `color`, `pattern` as for `led`, and an optional `otherColor` for a light that changes between two colours: what the light of the charger shows. The states are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs) |
| `menu` | List of `item`, with an optional list of `items` inside it. Empty for a model without a menu. The names are in [`RadioModel.cs`](../src/RadioSimulator.Engine/Models/RadioModel.cs), and an item without `items` must be one that the engine knows |
| `shortcuts` | Optional list of `shortcut`: `iconNumbers` (the main menu is a grid of icons that number keys open), `directChannelDial` (a number and Menu/OK select a channel), `signalValue` (Left three times and Right three times show the signal strength), `notifications` (Down selects missed calls and alarms on the home screen) |
