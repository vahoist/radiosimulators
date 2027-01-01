# How to help

Thank you for helping to make the simulator closer to the real radios. You can write in English, Ukrainian or Russian.

## Ways to help

- **[Report a mistake](https://github.com/vahoist/radiosimulators/issues/new/choose)** when the simulator does something that the real radio doesn't.
- **Suggest an improvement** on the same page.
- **Correct a translation.** The texts are in [`src/RadioSimulator.Ui/Resources`](src/RadioSimulator.Ui/Resources), with one file per language.
- **Change the code.** See below.

Issues are public. Please don't include personal data or the settings of radios in real use, such as frequencies and keys.

## Where the facts come from

A change in how a radio behaves needs a source: the maker's published user guide, with the page or section, or what you saw on a real radio. Say which one it is.

Describe the behaviour in your own words. Don't add text or drawings copied from a manual, the makers' logos or firmware. Don't use documents that are confidential or under export control.

## Changing the code

1. For a bigger change, open an issue first, so that we can agree on it before you spend time.
2. [README](README.md) explains how to run the app and what each folder holds.
3. Run `dotnet test`. Add a test for behaviour that you add or change.
4. A text in the interface must exist in English, Ukrainian and Russian. If you don't know one of the languages, say so in the pull request.
5. When you add, change or remove a function, update the FAQ in the same pull request: [`src/RadioSimulator.Ui/Faq/faq.json`](src/RadioSimulator.Ui/Faq/faq.json), in all three languages.
6. Open one small pull request per topic. Say what changes for the person who uses the simulator, and give the source.

Each pull request is reviewed and tested before it goes live. By contributing, you agree that your work is shared under the [MIT licence](LICENSE).
