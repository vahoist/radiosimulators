# Lab file format, version 1

A lab file (`.trbosim`) is a JSON file with all radios of a lab. The browser keeps the same text after every change. New fields that come later are optional, so older files still open.

| Field | Value |
| --- | --- |
| `formatVersion` | `1`, required |
| `radios` | List, up to 8 |

## `radios`

| Field | Value | Default |
| --- | --- | --- |
| `name` | Text, up to 24 characters | Required |
| `model` | `DP4400e`, `DP4800e`, `R7 with keypad`, `R7 without keypad` | Required |
| `x` | 0–20. Kilometres from the left side of the map | Required |
| `y` | 0–12. Kilometres from the top of the map | Required |
| `volume` | 0–10. 0 means that the radio is off | Required |
| `zone` | Number of the selected zone, starting at 1 | 1 |
| `channel` | Position of the channel knob, starting at 1 | 1 |
| `configuration` | The settings of the radio, in the [configuration format](configuration-format.md) | Required |
