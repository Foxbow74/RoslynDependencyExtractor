using System.Diagnostics;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class DependencyPropertyAnalyzer : AbstractAnalyzerEx<IFieldSymbol>
{
    public DependencyPropertyAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, IFieldSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas,
            d => d.AllMembers.Intersect(d.Data.UsedMembers).OfType<IFieldSymbol>().Where(e => e.IsStatic)
                .Where(e => e.Type.ToDisplayString() == "System.Windows.DependencyProperty"));
    }

    protected override Task Process(AnalyzerProjectData data, IFieldSymbol[] items, CancellationToken token)
    {
        foreach (var group in items.GroupBy(f=>f.ContainingType))
        {
            var t = group.Key;

            foreach (var fieldSymbol in group)
            {
                if(!fieldSymbol.Name.EndsWith("Property")) continue;
                var name = fieldSymbol.Name.Substring(0, fieldSymbol.Name.Length - "Property".Length);

                if (t.BaseType.ToDisplayString() == "object")
                {
                    var lst = t.GetMembers("Get" + name)
                        .Concat(t.GetMembers("Set" + name))
                        .OfType<IMethodSymbol>()
                        .Where(m => m.IsStatic).ToList();

                    foreach (var symbol in lst)
                    {
                        data.AddUsed(symbol);
                    }
                }
                else if(t.BaseType.ToDisplayString()== "System.Windows.DependencyObject")
                {
                    var lst = t.GetMembers(name)
                        .OfType<IMethodSymbol>()
                        .Where(m => m.IsStatic).ToList();

                    foreach (var symbol in lst)
                    {
                        data.AddUsed(symbol);
                    }
                }
                else
                {
                    Debugger.Break();
                }
            }

            
        }
        return Task.CompletedTask;
    }
}