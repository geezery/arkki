# Font test files

Two fonts with CFF outlines, one of each kind, for the tests of CFF subsets. The TrueType fonts the tests use are in
`samples/fonts`.

| File | What it is | Licence |
|---|---|---|
| `SourceSans3-Regular.otf` | Source Sans 3 Regular as Adobe publishes it (`adobe-fonts/source-sans`, branch `release`): a name-keyed font with global and local subroutines | SIL Open Font License 1.1, `SourceSans3-LICENSE.md` |
| `ArkkiTestCid-Regular.otf` | Some 150 Latin and Japanese characters of Source Han Sans JP Regular (`adobe-fonts/source-han-sans`), made by `python3 tools/make_cff_fixture.py`: a CID-keyed font with several font dictionaries, whose character ids (up to 44075) are not its glyph numbers (up to 156). It has a name of its own, since "Source" is a reserved font name | SIL Open Font License 1.1, `ArkkiTestCid-LICENSE.txt` |
