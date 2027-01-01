# Notes for Claude

Read [CONTRIBUTING.md](CONTRIBUTING.md) before you change the code.

## Keep the FAQ up to date

The page `/faq` explains to users how the simulator works. Its texts are in [`src/RadioSimulator.Ui/Faq/faq.json`](src/RadioSimulator.Ui/Faq/faq.json).

Each time you add, change or remove a function, in the same pull request:

1. Read the answers about it, and correct those that are no longer true.
2. Add a question when a user would ask how the new behaviour works.
3. Write all three languages: `en`, `uk` and `ru`.
4. Say in the pull request what you changed in the FAQ, or why it needs no change.

In an answer, `{text:Key}` gives the interface text with this key, so names of buttons stay right. The numbers, such as `{maxRadios}`, come from the code: see `FaqTexts.cs`.
