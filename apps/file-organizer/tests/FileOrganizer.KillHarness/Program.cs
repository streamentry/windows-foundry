using FileOrganizer.Core;

// Usage: FileOrganizer.KillHarness apply <journal> <folder>
//        FileOrganizer.KillHarness undo  <journal> <folder> <batch id>
// At every journal boundary it prints "BOUNDARY <name>" and waits for one line on stdin. The test either answers
// (continue) or terminates this process from outside, so the kill lands exactly at that boundary.
if (args.Length >= 2 && args[0] == "view") return View(args);
if (args.Length < 3) return 2;
var journal = new MoveJournal(args[1], point =>
{
    Console.Out.WriteLine("BOUNDARY " + point);
    Console.Out.Flush();
    if (Console.In.ReadLine() is null) Environment.Exit(3); // the test went away: stop without finishing the batch
});
if (args[0] == "apply")
{
    var results = journal.Apply(Organizer.Preview(args[2]));
    Console.Out.WriteLine("DONE " + results.Count(r => r.Moved));
}
else if (args[0] == "undo" && args.Length == 4)
{
    var report = journal.UndoLatest(args[2], args[3]);
    Console.Out.WriteLine("DONE " + report.CanRestore);
}
else return 2;
Console.Out.Flush();
return 0;

// Test-only, for CloudFilesPlaceholderTests. Each command runs one of the app's own checks in this process, which is a
// separate process from the sync provider, so the attributes and folder checks are the ones the app sees. It prints
// one line per result and exits. Commands:
//   view attrs <path>                                            ATTRS <hex>
//   view read <path>                                             reads the content (waits until the sync root answers)
//   view preview <folder>                                        PREVIEW <file names>
//   view filing <folder> <file>                                  FILING <reason or none>
//   view reconcile <folder> <file>                               RECONCILE <reason or none>, READ <whether the reader ran>
//   view apply <folder> <journal> <source> <destination> <length> <lastWriteUtcTicks>
//                                                                MOVE <moved> <message>, BATCH <id>
//   view undo <folder> <journal> <batch id>                      UNDO <can restore> <needs review>
static int View(string[] args)
{
    try
    {
        switch (args[1])
        {
            case "attrs":
                Console.Out.WriteLine("ATTRS 0x" + ((int)File.GetAttributes(args[2])).ToString("X"));
                break;
            case "read":
                File.ReadAllBytes(args[2]);
                Console.Out.WriteLine("READ done");
                break;
            case "preview":
                var plan = Organizer.Preview(args[2]);
                Console.Out.WriteLine("PREVIEW " + string.Join("|", plan.Items.Select(item => Path.GetFileName(item.Source))));
                break;
            case "filing":
                var invoice = new ConfirmedInvoice(args[3], new string('0', 64), "Contoso Ltd", "INV-7", "2026-03-04", "EUR", "10.00", false);
                var filing = InvoiceFiling.Plan(args[2], [invoice]);
                Console.Out.WriteLine("FILING " + (filing.Problems.TryGetValue(args[3], out var problem) ? problem : "none"));
                break;
            case "reconcile":
                bool read = false;
                var batch = InvoiceReconciliation.Scan(args[2], (_, _) => { read = true; return new InvoiceReview(args[3], [], []); });
                var document = batch.Documents.Single(d => d.Review.File == args[3]);
                Console.Out.WriteLine("RECONCILE " + (document.Review.Problems.Count > 0 ? string.Join("|", document.Review.Problems) : "none"));
                Console.Out.WriteLine("READ " + read);
                break;
            case "apply":
                // The plan as Preview would have recorded it before the file changed: length and last write time.
                var item = new PlannedMove(args[4], args[5], long.Parse(args[6]), new DateTime(long.Parse(args[7]), DateTimeKind.Utc), false);
                var journal = new MoveJournal(args[3]);
                foreach (var result in journal.Apply(new MovePlan(args[2], [item])))
                    Console.Out.WriteLine($"MOVE {result.Moved} {result.Message}");
                Console.Out.WriteLine("BATCH " + journal.InspectLatest(args[2])!.Id);
                break;
            case "undo":
                var report = new MoveJournal(args[3]).UndoLatest(args[2], args[4]);
                Console.Out.WriteLine($"UNDO {report.CanRestore} {report.NeedsReview}");
                break;
            default:
                return 2;
        }
        Console.Out.Flush();
        return 0;
    }
    catch (Exception ex)
    {
        Console.Out.WriteLine($"ERROR {ex.GetType().Name}: {ex.Message}");
        Console.Out.Flush();
        return 0;
    }
}
