// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("talk", "1.0.0", Label = "Talk module")]

// Agent sees every case and does everything with it; Client only its own, and comments them.
[assembly: FactoryRole("agent", "Agent",
    ReadAll = ["case", "memo", "folder", "plain"], Create = ["case", "memo", "folder", "plain"],
    Update = ["case"], History = ["case"], Comment = ["case", "memo", "folder"])]
[assembly: FactoryRole("client", "Client", ReadOwn = ["case"], Create = ["case"], Comment = ["case"])]
// Sees every case and neither changes nor comments any.
[assembly: FactoryRole("reader", "Reader", ReadAll = ["case"])]
// Sees and comments every case without changing any: it reads and leaves internal notes.
[assembly: FactoryRole("advisor", "Advisor", ReadAll = ["case"], Comment = ["case"])]
// Changes every case without commenting any.
[assembly: FactoryRole("editor", "Editor", ReadAll = ["case"], Update = ["case"])]
// Sees only its own cases, with their history.
[assembly: FactoryRole("watcher", "Watcher", ReadOwn = ["case"], Create = ["case"], History = ["case"], Comment = ["case"])]

namespace Osme.TestPackages.Talk;

/// <summary>A document that takes comments and attachments, with a final state.</summary>
[Document("Case", Comments = true, Attachments = true)]
[State("open", "Open", Tone = "info", Initial = true)]
[State("done", "Done", Tone = "success")]
[State("closed", "Closed", Final = true)]
[Transition("open", "done", "Finish")]
[Transition("done", "open", "Reopen")]
[Transition("done", "closed", "Close")]
public sealed class Case
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";
}

/// <summary>Takes comments and no attachments.</summary>
[Document("Memo", Comments = true)]
public sealed class Memo
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";
}

/// <summary>Takes attachments and no comments.</summary>
[Document("Folder", Attachments = true)]
public sealed class Folder
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";
}

/// <summary>Takes neither.</summary>
[Document("Plain")]
public sealed class Plain
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";
}
