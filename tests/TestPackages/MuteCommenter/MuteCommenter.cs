// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("mute_commenter", "1.0.0")]
// Comments a document that takes neither comments nor attachments: this package must not load.
[assembly: FactoryRole("chatter", "Chatter", ReadAll = ["ledger"], Comment = ["ledger"])]

namespace Osme.TestPackages.MuteCommenter;

[Document("Ledger")]
public sealed class Ledger
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";
}
