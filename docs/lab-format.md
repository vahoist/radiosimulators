# Lab file format, version 1

A lab file (`.trbosim`) is a JSON file with all radios of a lab. The browser keeps the same text after every change. New fields that come later are optional, so older files still open.

| Field | Value |
| --- | --- |
| `formatVersion` | `1`, required |
| `samplesVersion` | `2`. Without it, the channels "Group A", "Everyone", "Student 1" and "Student 2" of the first samples get their own frequencies |
| `radios` | List, up to 8 on the map |
| `repeaters` | List, up to 2 on the map, optional |

Every device can have `"onMap": false`. Then it is only in the list of devices and takes no part in calls. A lab has up to 30 devices.

Older files can have radios of the models `PD505` and `PT580H Plus`, and a list `baseStations` with TETRA base stations. The simulator no longer has them, so it opens such a file without them and names the devices that it left out.

## `radios`

| Field | Value | Default |
| --- | --- | --- |
| `name` | Text, up to 24 characters | Required |
| `model` | `DP4400e`, `DP4800e`, `DM4600e`, `R7`, `R7a`, `HP705`, `HP785`, `HM785` | Required |
| `x` | -50–70. Kilometres from left to right. 10 is the middle of the map | Required |
| `y` | -30–42. Kilometres from top to bottom. 6 is the middle of the map | Required |
| `volume` | 0–10. 0 means that the radio is off, unless it has a power key | Required |
| `isOn` | `true`, `false`. Only for a radio with a power key | `true` |
| `zone` | Number of the selected zone, starting at 1 | 1 |
| `channel` | Position of the channel knob, starting at 1 | 1 |
| `configuration` | The settings of the radio, in the [configuration format](configuration-format.md) | Required |

## `repeaters`

| Field | Value | Default |
| --- | --- | --- |
| `name`, `x`, `y` | Like a radio | Required |
| `model` | `SLR 5500` | Required |
| `isOn` | `true`, `false` | `true` |
| `configuration` | The settings of the repeater, described below | Required |

### `configuration` of a repeater

The names and allowed values follow the Motorola CPS 2.0 Online Help, MN006055A01-AB. The repeater works in digital single-site mode, with one channel.

| Field | Value |
| --- | --- |
| `formatVersion` | `1` |
| `general.alias`, `channel.name` | Text, up to 16 characters |
| `general.inactivityTimerMs` | 1000–7000, step 500 |
| `general.groupCallHangTimeMs`, `general.privateCallHangTimeMs`, `general.emergencyCallHangTimeMs` | 0–7000, step 500. Not longer than the inactivity timer |
| `channel.rxFrequencyMhz`, `channel.txFrequencyMhz` | In one band of the model. The radios have them the other way round |
| `channel.colorCode` | 0–15 |
| `channel.power` | `low`, `high`. The default is `high` |
| `security.authentication` | `disabled`, `enabled`, `migration`. The default is `disabled`, so that older files keep working. In CPS it is `enabled` |
| `security.rasKey` | 6–24 letters, digits or the signs `-` `_` `$` `#`. Required unless the authentication is `disabled` |
| `security.radioIdRangeCheck` | `true`, `false`. The default is `false` |
| `security.radioIdRanges` | Up to 64 items: `name`, `min`, `max` (1–16776415), `allow` (`true` by default). A blocked range wins. An allowed range blocks all other IDs. The help of CPS doesn't describe these two cases, so they are our choice |
