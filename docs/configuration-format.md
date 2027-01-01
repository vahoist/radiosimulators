# Configuration format, version 1

A configuration is a JSON file with the settings of one radio. The names and allowed values follow the Motorola CPS 2.0 Online Help, MN006055A01-AB (July 2019). The defaults are the simulator's own, because the help doesn't give them.

The app's "Check a configuration file" page explains every mistake in a file. Comments (`//`) and a comma after the last item are allowed.

## File

| Field | Value |
| --- | --- |
| `formatVersion` | `1`, required |
| `general`, `buttons`, `menu`, `privacy`, `ras` | Groups of settings, described below. `general` is required |
| `contacts`, `rxGroupLists`, `scanLists` | Lists, optional |
| `zones` | List, with at least one channel |

Names have up to 16 characters and must be unique in their list.

## `general`

| Field | Value | Default |
| --- | --- | --- |
| `radioId` | 1–16776415 | Required |
| `radioAlias` | Text, up to 16 characters | Required |
| `language` | `en`, `ru`, `uk`. The simulator's announcement languages, not a list from Motorola | `en` |
| `password` | Four digits in quotes. Leave it out for no password | None |
| `allTones` | `true`, `false` | `true` |
| `talkPermitTone` | `none`, `analog`, `digital`, `analogAndDigital` | `analogAndDigital` |
| `voiceAnnouncement` | `true`, `false` | `true` |
| `groupCallHangTimeMs`, `privateCallHangTimeMs` | 0–7000, step 500. How long PTT still answers the last call | 3000 |

## `buttons`

| Field | Value | Default |
| --- | --- | --- |
| `longPressMs` | 1000–3750, step 250 | 1500 |
| `emergencyShortPressMs` | 50–750, step 50 | 50 |
| `side1`, `side2`, `side3`, `emergency`, `p1`, `p2`, `p3`, `p4`, `p5`, `p6`, `up`, `down`, `left`, `right` | `{ "shortPress": …, "longPress": … }` | `unassigned` |

Functions: `unassigned`, `allAlertTones`, `batteryIndicator`, `channelAnnouncement`, `channelDown`, `channelUp`, `contacts`, `emergencyOff`, `emergencyOn`, `highLowPower`, `keypadLock`, `monitor`, `repeaterTalkaround`, `scan`, `selectMode`, `tightNormalSquelch`, `voiceAnnouncement`, `zoneDown`, `zoneSelection`, `zoneToggle`, `zoneUp`. Each radio model has only some of the buttons and functions.

## `menu`

| Field | Value | Default |
| --- | --- | --- |
| `hangTimeSeconds` | 5, 10, 15, 20, 25, 30, 60, 120 or `"infinite"` | 10 |
| `items` | List of `zone`, `contacts`, `scan`, `utilities` | All |

## `privacy`

| Field | Value | Default |
| --- | --- | --- |
| `type` | `none`, `basic`, `enhanced` | `none` |
| `basicKey` | 1–255, only with `basic` | Required with `basic` |
| `keys` | 1 to 16 items, only with `enhanced`: `id` (1–255), `name`, `value` (up to ten hexadecimal digits, in quotes) | Required with `enhanced` |
| `symmetricKeys` | Up to 16 keys of Symmetric Privacy (AES), not with `basic`: `id` (1–255), `name`, `value` (up to 64 hexadecimal digits, in quotes) | None |

The simulator only compares keys. It doesn't encrypt anything, so use training keys and never real ones.

## `ras`

Restricted Access to System protects a repeater. Direct calls don't use it.

| Field | Value | Default |
| --- | --- | --- |
| `keys` | Up to 16 items: `name`, `value` (6–24 letters, digits or the signs `-` `_` `$` `#`) | None |

CPS gives every new radio and repeater the key `000000`. Here, a file without `ras` means a radio without a key, so that older files keep working.

## Lists

| List | Fields of each item |
| --- | --- |
| `contacts` | `name`, `callType` (`group`, `private`, `all`), `callId` (1–16776415; leave it out for `all`) |
| `rxGroupLists` | `name`, `contacts` (names of group contacts) |
| `scanLists` | `name`, `hangTimeMs` (500–10000, step 500, default 2000), `channels` (items with `zone` and `channel`) |
| `zones` | `name`, `channels` in the order of the channel knob |

## Channel

| Field | Value | Default |
| --- | --- | --- |
| `name` | Text | Required |
| `type` | `analog`, `digital` | Required |
| `rxFrequencyMhz`, `txFrequencyMhz` | 136–527. All frequencies of a radio must be in one band of its model | Required |
| `rxOnly` | `true`, `false` | `false` |
| `allowTalkaround` | `true`, `false`. A digital channel needs two different frequencies | `false` |
| `power` | `low`, `high` | `high` |
| `timeOutTimerSeconds` | 15–495, step 15. Analogue channels also allow `"infinite"` | 60 |
| `rekeyDelaySeconds` | 0–255 | 0 |
| `admitCriteria` | `always`, `channelFree`, `colorCodeFree` (digital), `correctPl` (analogue, needs `rxTplHz` or `rxDpl`) | `always` |
| `scanList` | Name of a scan list | None |

Digital channels also have:

| Field | Value | Default |
| --- | --- | --- |
| `colorCode` | 0–15 | Required |
| `timeSlot` | 1, 2. Used only with a repeater | 1 |
| `contact` | Name of a contact. Without it, PTT can't start a call | None |
| `rxGroupList` | Name of an RX group list | None |
| `inCallCriteria` | `always`, `followAdmitCriteria`. Whether PTT works during a call that the radio plays | `followAdmitCriteria` |
| `privacy` | `true`, `false`. Scrambles what the radio transmits | `false` |
| `privacyKey` | Name of a key, only with `enhanced` privacy | None |
| `symmetricKey` | Name of a symmetric key (AES Alias). Not together with `privacy` | None |
| `fixedPrivacyKey` | `true`, `false`. The radio decrypts only with the key that the channel transmits with | `false` |
| `ignoreClearVoice` | `true`, `false`. The radio doesn't play calls without privacy | `false` |
| `rasKey` | Name of a RAS key (RAS Alias), for a repeater | None |

Analogue channels also have:

| Field | Value | Default |
| --- | --- | --- |
| `bandwidthKhz` | 12.5, 20, 25 | 12.5 |
| `squelch` | `normal`, `tight` | `normal` |
| `rxTplHz`, `txTplHz` | 67.0–255.0, step 0.1 | None |
| `rxDpl`, `txDpl` | Three octal digits in quotes, instead of a TPL tone | None |
