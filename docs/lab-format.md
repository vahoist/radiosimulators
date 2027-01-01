# Lab file format, version 1

A lab file (`.trbosim`) is a JSON file with all radios of a lab. The browser keeps the same text after every change. New fields that come later are optional, so older files still open.

| Field | Value |
| --- | --- |
| `formatVersion` | `1`, required |
| `samplesVersion` | `2`. Without it, the channels "Group A", "Everyone", "Student 1" and "Student 2" of the first samples get their own frequencies |
| `radios` | List, up to 8 on the map |
| `repeaters` | List, up to 2 on the map, optional |
| `exercise` | A task for a student, described below, optional |

Every device can have `"onMap": false`. Then it is only in the list of devices and takes no part in calls. A lab has up to 30 devices. It can also have a `key`, a text of up to 24 characters that no other device has. The checks of an exercise use it, and the user doesn't see it.

Older files can have radios of the models `PD505` and `PT580H Plus`, and a list `baseStations` with TETRA base stations. The simulator no longer has them, so it opens such a file without them and names the devices that it left out.

## `radios`

| Field | Value | Default |
| --- | --- | --- |
| `name` | The Radio Alias. The simulator writes it for its older versions, and doesn't read it: the name of a radio is `general.radioAlias` of its `configuration` | Optional |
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
| `name` | Text, up to 24 characters | Required |
| `x`, `y` | Like a radio | Required |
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

## `exercise`

A teacher makes an exercise on the page "Exercises" and saves it to a file. It is also possible to save a lab to a file and to add this part with a text editor. The student opens the file in the lab, does the task, saves the result and sends it back. The result is in the same file, and the teacher sees it after opening the file. It isn't protected against changes by hand.

The [exercises of the simulator](../src/RadioSimulator.Engine/Labs/Exercises) are files of the same format.

| Field | Value |
| --- | --- |
| `title`, `task` | Texts, required |
| `steps` | List of texts, optional |
| `checks` | List of checks, at least one |
| `id` | A GUID, such as `3f6c1a52-8b0e-4d17-9c44-e2a75d0b61f8`, optional. The page "Exercises" makes it, and it stays the same after a change. A copy gets a new one. A file without a GUID gets one when it is opened for editing. In older files, an exercise of the simulator has a name here, such as `private-call` |
| `editingForbidden` | `true`: the page "Exercises" doesn't let anybody edit or copy the exercise. It can still be started, and its result can be saved. The default is `false`. The author saves two files, one with this field and one without it. It doesn't protect the file against changes by hand |
| `stepsDone` | Written by the simulator: the numbers of the steps that the student has ticked, starting at 1. The lab doesn't check them |
| `completedAt` | Written by the simulator when every check is met for the first time |

A text is an object with one or more of the languages `en`, `uk` and `ru`, up to 2000 characters each. Another language replaces a missing one.

Each check has a `text` and one of these two:

| Check | Fields | When it is met |
| --- | --- | --- |
| `setting` | `device`: key of a radio or a repeater. `path`: a field of its `configuration`, such as `zones[0].channels[0].colorCode`. `[]` stands for any item of a list. `value`: the expected value. For an item of a list, an object with the fields that must be equal | While the device has the value |
| `call` | `from`, `to`: keys of two radios. `callType`: `group`, `private` or `all`, optional. `through`: key of the repeater that must send the call on, optional | After `to` has heard such a call. An alarm or a scrambled voice doesn't count. The simulator writes the time to `passedAt` |

```json
"exercise": {
  "title": { "en": "Set up a private call" },
  "task": { "en": "Student 1 must call only Student 2." },
  "checks": [
    {
      "text": { "en": "Student 1 has a private contact with the ID 2" },
      "setting": { "device": "caller", "path": "contacts[]", "value": { "callType": "private", "callId": 2 } }
    },
    {
      "text": { "en": "Student 2 has heard the call" },
      "call": { "from": "caller", "to": "receiver", "callType": "private" }
    }
  ]
}
```
