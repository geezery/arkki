"""Makes tests/Arkki.Tests/Data/Fonts/ArkkiTestCid-Regular.otf. Needs fontTools.

    python3 tools/make_cff_fixture.py SourceHanSansJP-Regular.otf tests/Arkki.Tests/Data/Fonts/ArkkiTestCid-Regular.otf

The source is SubsetOTF/JP/SourceHanSansJP-Regular.otf of github.com/adobe-fonts/source-han-sans (SIL Open Font
License 1.1). The subset is renamed, as the licence asks of a changed font whose name is reserved.
"""
import sys
from fontTools import subset
from fontTools.ttLib import TTFont

source, out = sys.argv[1:]
NAME = "ArkkiTestCID"
text = "".join(map(chr, range(0x20, 0x7F))) + "äöåÄÖÅéüßñ€–" \
    "日本語組版印刷文書請求書領収証東京大阪合計金額年月日円税込明細漢字かなカナあいうえおアイウエオ。、「」"

options = subset.Options()
options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
options.notdef_outline = True
options.drop_tables += ["BASE", "VORG", "vhea", "vmtx", "GSUB", "GPOS", "DSIG"]
font = TTFont(source, recalcTimestamp=False)
subsetter = subset.Subsetter(options)
subsetter.populate(text=text)
subsetter.subset(font)

names = {1: "Arkki Test CID", 3: "Arkki Test CID 1.0", 4: "Arkki Test CID Regular", 6: NAME + "-Regular"}
font["name"].names = [r for r in font["name"].names if r.platformID == 3 and r.langID == 0x409]
for record in font["name"].names:
    if record.nameID in names:
        record.string = names[record.nameID]
cff = font["CFF "].cff
cff.fontNames = [NAME + "-Regular"]
top = cff.topDictIndex[0]
top.FullName, top.FamilyName = "Arkki Test CID Regular", "Arkki Test CID"
for i, dictionary in enumerate(top.FDArray):
    dictionary.FontName = f"{NAME}-Regular-{i}"
font.save(out)
