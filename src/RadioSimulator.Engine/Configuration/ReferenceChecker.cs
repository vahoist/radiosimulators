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

        FindDuplicates("privacy.keys", configuration.Privacy.Keys, key => key.Name);
        foreach (var (key, index) in configuration.Privacy.Keys.Select((key, index) => (key, index))
            .Where(item => configuration.Privacy.Keys.Take(item.index).Any(earlier => earlier.Id == item.key.Id)))
        {
            problems.Add(new($"privacy.keys[{index}].id", ProblemKind.Duplicate, key.Id));
        }

        var contacts = configuration.Contacts.ToLookup(contact => contact.Name);
        var groupLists = configuration.RxGroupLists.Select(list => list.Name).ToHashSet();
        var scanLists = configuration.ScanLists.Select(list => list.Name).ToHashSet();
        var zones = configuration.Zones.ToLookup(zone => zone.Name);

        foreach (var (list, index) in configuration.RxGroupLists.Select((list, index) => (list, index)))
        {
            foreach (var (name, member) in list.Contacts.Select((name, member) => (name, member)))
            {
                var path = $"rxGroupLists[{index}].contacts[{member}]";
                Expect(contacts.Contains(name), name, path);
                if (contacts.Contains(name) && contacts[name].First().CallType != CallType.Group)
                {
                    problems.Add(new(path, ProblemKind.GroupCallExpected, name));
                }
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
                Expect(scanLists.Contains(channel.ScanList ?? ""), channel.ScanList, $"{path}.scanList");
            }
        }

        // 2.46.1.40 and 2.46.1.52
        void CheckPrivacy(DigitalSettings? digital, string path)
        {
            if (digital is null)
            {
                return;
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
