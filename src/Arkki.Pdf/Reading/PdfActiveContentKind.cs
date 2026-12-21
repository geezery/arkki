namespace Arkki.Pdf.Reading;

/// <summary>What a piece of active content does when a viewer lets it: see <see cref="PdfReader.GetActiveContent"/>.</summary>
public enum PdfActiveContentKind
{
    /// <summary>An action of a kind this list does not name; <see cref="PdfActiveContentItem.Type"/> tells which.</summary>
    Other,
    /// <summary>Runs a script.</summary>
    JavaScript,
    /// <summary>Starts a program or opens a file on the computer.</summary>
    Launch,
    /// <summary>Opens an address, usually on the web.</summary>
    Uri,
    /// <summary>Sends the form's values to an address.</summary>
    SubmitForm,
    /// <summary>Fills the form from a file.</summary>
    ImportData,
    /// <summary>Empties the form's fields.</summary>
    ResetForm,
    /// <summary>Opens a place in another PDF file.</summary>
    RemoteDocument,
    /// <summary>Opens a place in a PDF file embedded in this one.</summary>
    EmbeddedDocument,
    /// <summary>Runs a command of the viewer by its name, such as "Print" or "NextPage".</summary>
    Named,
    /// <summary>Hides or shows fields and annotations.</summary>
    Hide,
    /// <summary>Plays a sound.</summary>
    Sound,
    /// <summary>Plays a film.</summary>
    Movie,
    /// <summary>Plays media, possibly from outside the file.</summary>
    Rendition,
    /// <summary>Interactive media, such as Flash or a 3D model, with files and scripts of its own.</summary>
    RichMedia,
    /// <summary>A file inside this one, which a person can save or open.</summary>
    EmbeddedFile,
    /// <summary>
    /// An XFA form: a second, XML description of the form, which some viewers use in place of the pages. It can hold
    /// scripts and addresses of its own, which are not listed.
    /// </summary>
    XfaForm,
    /// <summary>Data the file leaves in another file or at an address, for the viewer to fetch.</summary>
    ExternalStream,
}
