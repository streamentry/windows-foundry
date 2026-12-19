using FileOrganizer.Core;

// Usage: FileOrganizer.KillHarness apply <journal> <folder>
//        FileOrganizer.KillHarness undo  <journal> <folder> <batch id>
// At every journal boundary it prints "BOUNDARY <name>" and waits for one line on stdin. The test either answers
// (continue) or terminates this process from outside, so the kill lands exactly at that boundary.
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
