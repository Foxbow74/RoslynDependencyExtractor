using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class CheckMethodsUsedByInterface : AbstractAnalyzerEx<IMethodSymbol>
{
    public override string Name => "Check Methods Used By Interface Analyzer";

    protected override IEnumerable<(AnalyzerProjectData, IMethodSymbol[])> SlicePortions(
        IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllMembers.OfType<IMethodSymbol>());
    }

    protected override Task Process(
        AnalyzerProjectData projectData,
        IMethodSymbol[] chunk,
        CancellationToken token)
    {
        foreach (var usedMethod in chunk)
        {
            if (AnalyzerState.UsedMembers.Contains(usedMethod) && !usedMethod.IsStatic)
            {
                var bt = usedMethod.ContainingType.ToDisplayString();
                foreach (var methodSymbol in projectData.Data.AllMembers.OfType<IMethodSymbol>().Where(e=>e.Name==usedMethod.Name))
                {
                    if(AnalyzerState.UsedMembers.Contains(methodSymbol)) continue;
                    
                    //if (methodSymbol.ContainingType.BaseTypes().Any(t => t.ToDisplayString() == bt))
                    //{
                    //    var ovm = methodSymbol.OverriddenMethod;
                    //    while (ovm != null)
                    //    {
                    //        if (ovm.ToDisplayString() == usedMethod.ToDisplayString())
                    //        {
                    //            AnalyzerState.UsedMembers.Add(methodSymbol);
                    //        }

                    //        ovm = ovm.OverriddenMethod;
                    //    }
                    //}

                    if (methodSymbol.ContainingType.Interfaces.Any(t => t.ToDisplayString() == bt))
                    {
                        var implementation = methodSymbol.ContainingType.FindImplementationForInterfaceMember(usedMethod);
                        if (implementation is {} symbol)
                        {
                            projectData.AddUsedMember(symbol, projectData.Data.AllMembers);
                        }
                    }
                }
            }
        }
        return Task.CompletedTask;
    }
}