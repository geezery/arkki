using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// The order form that goes with the lamp catalogue, made for one dealer: what the seller knows is filled in and locked,
/// the rest is chosen from lists. One list takes a value of the dealer's own, another takes several choices.
/// </summary>
internal static class OrderForm
{
    private static readonly Color Ink = Color.FromHex("#1E1C1A"), Clay = Color.FromHex("#B9502D"), Sand = Color.FromHex("#F5F0E7"), Muted = Color.FromHex("#6F685F");

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Order form, Lumo 2027", "Lumo");
        doc.Tagged = true;
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        var kit = new FormKit(type.Sans, Ink);
        var small = new TextStyle(type.Sans, 8, Ink: Muted, LineHeight: 1.4);
        Element Head(string text) => new TextBlock(text, new TextStyle(type.Display, 17, Ink: Clay)) { HeadingLevel = 2 };
        (string Name, string Kind, string[] Finishes)[] lamps = [("Kaste", "Pendant", ["Opal and brass", "Opal and black"]), ("Hanki", "Table lamp", ["Chalk", "Clay", "Ink"]), ("Kurki", "Floor lamp", ["Ink", "Brass"])];
        var chosen = new Row { Spacing = 12 };
        foreach (var (name, kind, finishes) in lamps)
        {
            string id = name.ToLowerInvariant();
            chosen.Add(Len.Star(), new Column(
                new TextBlock(name, new TextStyle(type.Display, 20, Ink: Ink)), new TextBlock(kind, small),
                kit.Choice("Finish", id + ".finish", finishes, finishes[0], description: $"Finish of the {name}"),
                kit.Text("Pieces", id + ".pieces", maxLength: 4, description: $"How many {name} lamps"),
                kit.Check("With dimmer", id + ".dimmer", description: $"{name} with dimmer")) { Spacing = 7 }.Padding(13).Background(Sand, 6));
        }

        new FlowDocument
        {
            Margins = Margins.Mm(17, 0, 17, 12),
            PageBackground = (c, _) => { c.SetFillColor(Clay); c.FillRect(0, 0, c.Page.Width, 88); },
            Footer = _ => new TextBlock("Prices of the 2027 catalogue apply. We confirm every order within two working days.", small, HAlign.Center),
            Content = new Column(
                new Spacer(22),
                new Row { VerticalAlign = VAlign.Middle }
                    .Add(Len.Star(), new TextBlock("Lumo", new TextStyle(type.Display, 38, Ink: Color.White)))
                    .Add(Len.Auto(), new TextBlock("Order form 2027", new TextStyle(type.Sans, 13, Ink: Color.White)) { HeadingLevel = 1 }),
                new Spacer(30),
                Head("Dealer"),
                FormKit.Beside(kit.Text("Name", "dealer.name", "Valon Talo Oy", readOnly: true), kit.Text("Dealer number", "dealer.number", "D-2041", readOnly: true), kit.Text("Your order number", "reference")),
                Head("Lamps"), chosen,
                Head("Spare parts"),
                new Row { Spacing = 14 }
                    .Add(Len.Star(), kit.List("Parts to add (choose several)", "parts", ["Shade, opal glass", "Shade, steel", "Cord 2.5 m", "Cord 4 m", "Dimmer foot", "LED unit 9 W"], ["Cord 4 m"]))
                    .Add(Len.Star(), kit.Text("Anything else", "notes", lines: 6)),
                Head("Delivery"),
                new Row { Spacing = 14 }
                    .Add(Len.Star(), new Column(kit.Radio("One delivery when all is ready", "delivery", "together", "How we deliver", on: true), kit.Radio("Each lamp as soon as it is ready", "delivery", "parts", "How we deliver"), kit.Radio("We pick up in Fiskars", "delivery", "pickup", "How we deliver")) { Spacing = 4 })
                    .Add(Len.Star(), new Column(kit.Choice("Week wanted", "week", ["Week 12", "Week 13", "Week 14", "Week 15"], editable: true, description: "Delivery week; choose one or write your own"), kit.Choice("Pallet", "pallet", ["No pallet", "EUR pallet", "Half pallet"], "EUR pallet")) { Spacing = 6 }),
                FormKit.Beside(kit.Text("Ordered by", "buyer"), kit.Signature("Signature", "signature", 40))) { Spacing = 10 },
        }.RenderTo(doc);
        return doc.ToArray();
    }
}
