namespace ThemeSchedule.Core;
public sealed record ThemeState(bool? AppsLight,bool? SystemLight,bool? HighContrast);
public sealed record ThemeObservation(string Setting,string State);
public static class ThemeGuard
{
    public static IReadOnlyList<ThemeObservation> Compare(ThemeState baseline,ThemeState current)
    {
        var rows=new List<ThemeObservation>();
        void Add(string label,bool? a,bool? b)
        {
            string state=a is null||b is null?"Unknown":a==b?"Unchanged":"Changed";
            rows.Add(new(label,state));
        }
        Add("App theme",baseline.AppsLight,current.AppsLight);
        Add("System theme",baseline.SystemLight,current.SystemLight);
        Add("High contrast",baseline.HighContrast,current.HighContrast);
        return rows.AsReadOnly();
    }
    public static string Describe(bool? value,string yes,string no)=>value is true?yes:value is false?no:"Unknown";
}
