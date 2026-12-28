using System.Globalization;

namespace Arkki.Pdf.Reading;

/// <summary>
/// The names of the signs of the font ZapfDingbats, a1 to a206, and the characters they stand for. The Adobe Glyph List
/// Specification reads a glyph name by this list only in that font: elsewhere "a12" is a name that tells nothing.
/// </summary>
/// <remarks>The list is Adobe's zapfdingbats.txt (THIRD-PARTY-NOTICES.md): the number of each name and its character, in hexadecimal.</remarks>
internal static class DingbatNames
{
    private const string List =
        "1:2701 2:2702 3:2704 4:260E 5:2706 6:271D 7:271E 8:271F 9:2720 10:2721 11:261B 12:261E 13:270C 14:270D 15:270E 16:270F 17:2711 18:2712 " +
        "19:2713 20:2714 21:2715 22:2716 23:2717 24:2718 25:2719 26:271A 27:271B 28:271C 29:2722 30:2723 31:2724 32:2725 33:2726 34:2727 35:2605 " +
        "36:2729 37:272A 38:272B 39:272C 40:272D 41:272E 42:272F 43:2730 44:2731 45:2732 46:2733 47:2734 48:2735 49:2736 50:2737 51:2738 52:2739 " +
        "53:273A 54:273B 55:273C 56:273D 57:273E 58:273F 59:2740 60:2741 61:2742 62:2743 63:2744 64:2745 65:2746 66:2747 67:2748 68:2749 69:274A " +
        "70:274B 71:25CF 72:274D 73:25A0 74:274F 75:2751 76:25B2 77:25BC 78:25C6 79:2756 81:25D7 82:2758 83:2759 84:275A 85:276F 86:2771 87:2772 " +
        "88:2773 89:2768 90:2769 91:276C 92:276D 93:276A 94:276B 95:2774 96:2775 97:275B 98:275C 99:275D 100:275E 101:2761 102:2762 103:2763 104:2764 " +
        "105:2710 106:2765 107:2766 108:2767 109:2660 110:2665 111:2666 112:2663 117:2709 118:2708 119:2707 120:2460 121:2461 122:2462 123:2463 " +
        "124:2464 125:2465 126:2466 127:2467 128:2468 129:2469 130:2776 131:2777 132:2778 133:2779 134:277A 135:277B 136:277C 137:277D 138:277E " +
        "139:277F 140:2780 141:2781 142:2782 143:2783 144:2784 145:2785 146:2786 147:2787 148:2788 149:2789 150:278A 151:278B 152:278C 153:278D " +
        "154:278E 155:278F 156:2790 157:2791 158:2792 159:2793 160:2794 161:2192 162:27A3 163:2194 164:2195 165:2799 166:279B 167:279C 168:279D " +
        "169:279E 170:279F 171:27A0 172:27A1 173:27A2 174:27A4 175:27A5 176:27A6 177:27A7 178:27A8 179:27A9 180:27AB 181:27AD 182:27AF 183:27B2 " +
        "184:27B3 185:27B5 186:27B8 187:27BA 188:27BB 189:27BC 190:27BD 191:27BE 192:279A 193:27AA 194:27B6 195:27B9 196:2798 197:27B4 198:27B7 " +
        "199:27AC 200:27AE 201:27B1 202:2703 203:2750 204:2752 205:276E 206:2770";

    private static readonly Dictionary<string, string> Names = List.Split(' ').Select(e => e.Split(':'))
        .ToDictionary(e => "a" + e[0], e => ((char)int.Parse(e[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)).ToString(), StringComparer.Ordinal);

    /// <summary>The sign with this name; null for a name that is not of the list.</summary>
    public static string? Of(string name) => Names.GetValueOrDefault(name);
}
