namespace RadioSimulator.Engine.Configuration;

/// <summary>Finds repeated names, and names that point to something that isn't in the file.</summary>
internal static class ReferenceChecker
{
    public static void Check(RadioConfiguration configuration, List<ConfigurationProblem> problems)
    {
        FindDuplicates("contacts", configuration.Contacts, contact => contact.Name);
        FindDuplicates("rxGroupLists", configuration.RxGroupLists, list => list.Name);
        FindDuplicates("scanLists", configuration.ScanLists, list => list.Name);
        FindDuplicates("zones", configuration.Zones, zone => zone.Name);

        CheckKeys("privacy.keys", configuration.Privacy.Keys);
        CheckKeys("privacy.symmetricKeys", configuration.Privacy.SymmetricKeys);
        FindDuplicates("ras.keys", configuration.RasKeys, key => key.Name);

        var contacts = configuration.Contacts.ToLookup(contact => contact.Name);
        var groupLists = configuration.RxGroupLists.Select(list => list.Name).ToHashSet();
        var scanLists = configuration.ScanLists.Select(list => list.Name).ToHashSet();
        var zones = configuration.Zones.ToLookup(zone => zone.Name);

        foreach (var (list, index) in configuration.RxGroupLists.Select((list, index) => (list, index)))
        {
            foreach (var (name, member) in list.Contacts.Select((name, member) => (name, member)))
            {
                ExpectGroup(name, $"rxGroupLists[{index}].contacts[{member}]");
            }
        }

        foreach (var (list, index) in configuration.ScanLists.Select((list, index) => (list, index)))
        {
            foreach (var (member, position) in list.Channels.Select((member, position) => (member, position)))
            {
                var path = $"scanLists[{index}].channels[{position}]";
                Expect(zones.Contains(member.Zone), member.Zone, $"{path}.zone");
                if (zones.Contains(member.Zone))
                {
                    Expect(
                        zones[member.Zone].First().Channels.Any(channel => channel.Name == member.Channel),
                        member.Channel, $"{path}.channel");
                }
            }
        }

        foreach (var (zone, index) in configuration.Zones.Select((zone, index) => (zone, index)))
        {
            FindDuplicates($"zones[{index}].channels", zone.Channels, channel => channel.Name);
            foreach (var (channel, position) in zone.Channels.Select((channel, position) => (channel, position)))
            {
                var path = $"zones[{index}].channels[{position}]";
                Expect(contacts.Contains(channel.Digital?.Contact ?? ""), channel.Digital?.Contact, $"{path}.contact");
                Expect(groupLists.Contains(channel.Digital?.RxGroupList ?? ""), channel.Digital?.RxGroupList, $"{path}.rxGroupList");
                CheckPrivacy(channel.Digital, path);
                Expect(configuration.RasKeys.Any(key => key.Name == channel.Digital?.RasKey), channel.Digital?.RasKey, $"{path}.rasKey");
                Expect(scanLists.Contains(channel.ScanList ?? ""), channel.ScanList, $"{path}.scanList");
            }
        }

        CheckTetra();

        void CheckTetra()
        {
            var talkGroups =
                from zone in configuration.Zones.Select((zone, index) => (zone, index))
                from channel in zone.zone.Channels.Select((channel, index) => (channel, index))
                where channel.channel.Tetra is not null
                select (zone.zone, Settings: channel.channel.Tetra!, Path: $"zones[{zone.index}].channels[{channel.index}]");
            foreach (var (zone, settings, path) in talkGroups)
            {
                ExpectGroup(settings.Contact, $"{path}.contact");
                if (settings.Mode != zone.Channels.Select(channel => channel.Tetra).OfType<TetraSettings>().First().Mode)
                {
                    problems.Add(new($"{path}.mode", ProblemKind.OneModePerFolder));
                }
            }
            if (talkGroups.Any() && configuration.Tetra is null)
            {
                problems.Add(new("tetra", ProblemKind.Missing));
            }
            var statuses = configuration.Tetra?.StatusMessages ?? [];
            FindDuplicates("tetra.statusMessages", statuses, status => status.Name);
            problems.AddRange(statuses
                .Select((status, index) => (status.Number, index))
                .Where(item => statuses.Take(item.index).Any(status => status.Number == item.Number))
                .Select(item => new ConfigurationProblem($"tetra.statusMessages[{item.index}].number", ProblemKind.Duplicate, item.Number)));
            var emergency = configuration.Tetra?.EmergencyContact;
            Expect(contacts.Contains(emergency ?? ""), emergency, "tetra.emergencyContact");
        }

        void ExpectGroup(string name, string path)
        {
            Expect(contacts.Contains(name), name, path);
            if (contacts.Contains(name) && contacts[name].First().CallType != CallType.Group)
            {
                problems.Add(new(path, ProblemKind.GroupCallExpected, name));
            }
        }

        void CheckKeys(string path, IReadOnlyList<PrivacyKey> keys)
        {
            FindDuplicates(path, keys, key => key.Name);
            problems.AddRange(keys
                .Select((key, index) => (key.Id, index))
                .Where(item => keys.Take(item.index).Any(earlier => earlier.Id == item.Id))
                .Select(item => new ConfigurationProblem($"{path}[{item.index}].id", ProblemKind.Duplicate, item.Id)));
        }

        // 2.46.1.40, 2.46.1.52 and 2.46.1.53
        void CheckPrivacy(DigitalSettings? digital, string path)
        {
            if (digital is null)
            {
                return;
            }
            if (digital.SymmetricKey is { } symmetric)
            {
                if (digital.IsPrivate || configuration.Privacy.Type == PrivacyType.Basic)
                {
                    problems.Add(new($"{path}.symmetricKey", ProblemKind.OnePrivacyOnly));
                }
                else
                {
                    Expect(configuration.Privacy.SymmetricKeys.Any(key => key.Name == symmetric), symmetric, $"{path}.symmetricKey");
                }
            }
            if (digital.IsPrivate && configuration.Privacy.Type == PrivacyType.None)
            {
                problems.Add(new($"{path}.privacy", ProblemKind.PrivacyTypeNeeded));
            }
            else if (digital.PrivacyKey is { } name)
            {
                if (configuration.Privacy.Type != PrivacyType.Enhanced)
                {
                    problems.Add(new($"{path}.privacyKey", ProblemKind.EnhancedPrivacyOnly));
                }
                Expect(
                    configuration.Privacy.Type != PrivacyType.Enhanced || configuration.Privacy.Keys.Any(key => key.Name == name),
                    name, $"{path}.privacyKey");
            }
            else if (digital.IsPrivate && configuration.Privacy.Type == PrivacyType.Enhanced)
            {
                problems.Add(new($"{path}.privacyKey", ProblemKind.Missing));
            }
        }

        // An empty name is already reported as missing.
        void Expect(bool found, string? name, string path)
        {
            if (!found && !string.IsNullOrWhiteSpace(name))
            {
                problems.Add(new(path, ProblemKind.NotFound, name));
            }
        }

        void FindDuplicates<T>(string path, IReadOnlyList<T> items, Func<T, string> nameOf)
        {
            var seen = new HashSet<string>();
            for (var index = 0; index < items.Count; index++)
            {
                var name = nameOf(items[index]);
                if (!string.IsNullOrWhiteSpace(name) && !seen.Add(name))
                {
                    problems.Add(new($"{path}[{index}].name", ProblemKind.Duplicate, name));
                }
            }
        }
    }
}
