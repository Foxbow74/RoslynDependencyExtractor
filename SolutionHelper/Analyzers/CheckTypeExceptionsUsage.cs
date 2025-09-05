using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class CheckTypeExceptionsUsage : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public CheckTypeExceptionsUsage(bool inOther)
    {
        InOther = inOther;
    }


    private static readonly HashSet<string> ИсключенияCommon;

    private static readonly HashSet<string> Исключения;

    static CheckTypeExceptionsUsage()
    {
        Исключения = """
                     EntityTypeConfiguration
                     FunctionConfiguration
                     """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        ИсключенияCommon = """
                           App
                           Program
                           Application
                           ModuleBase
                           IEntity
                           TestClassAttribute
                           FactAttribute
                           IRemoteService
                           """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

    }


    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(
        IEnumerable<AnalyzerProjectData> projectDatas)
    {
        foreach (var tuple in projectDatas.SelectMany(data => data.AllTypes.Chunk(ChunkSize).Select(c => (data, c))))
        {
            yield return tuple;
        }
    }

    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols,
        CancellationToken token)
    {
        foreach (var type in symbols)
        {
            if (CheckИсключения(projectData, type, Исключения) || UsedAsException(projectData, type, ИсключенияCommon))
            {
                projectData.AddUsed(type);
            }
        }
    }


    private bool UsedAsException(AnalyzerProjectData projectData, INamedTypeSymbol type, HashSet<string> exceptional)
    {
        var formUid = type.GetAttributes().FirstOrDefault(e => e.AttributeClass!.Name == "FormUIdAttribute");
        if (formUid != null)
        {
            //SELECT DISTINCT f.UId FROM Reporting.Report r JOIN Navigation.Form f ON f.Id = r.ParametersFormId
            var ids = """
                      7DB7517D-23EC-4BE8-9F1B-EC9DC82F70EE
                      AF7E23F1-D036-4850-BBA8-F9C9D78CFC0E
                      A733EEEC-80AC-4588-83D8-AF3617BC60D8
                      D071C06A-BB68-4025-8F30-0930141C7DC5
                      FB8E6399-18F5-4795-84A8-A9F0360B96CB
                      80961203-A934-49E8-B2CE-A6C69F4D068E
                      03206752-94CE-4BED-A26E-514E190454CC
                      5A4BBCFC-0E71-4984-B359-EAD5B12BC8A9
                      174523DD-1F83-4E6A-8128-A156365DEE40
                      3E8F8908-3450-4680-8E82-5E9E336462C0
                      0DD84FB4-F97B-48EE-ABA5-3B8D9AACD8AF
                      78334707-68CE-48CE-8A89-B98A20B95B61
                      A117E3D9-2B22-4F9B-974B-2245BAA5E5F2
                      5AF5844A-08A5-4E5F-B605-D4CA3D718625
                      A54D9870-F959-439D-B5BB-52B0A62FA1E0
                      B6C34A2A-F30A-46BC-8ECF-F5DAF4572CF9
                      FF8A6833-5727-459A-8F07-640BDB9A2551
                      79B87BC6-906E-43D7-AB9C-B9CD670F6B67
                      7A6DEB76-FF1B-453A-A701-4F718926BD4C
                      F38E2B9D-ECE7-4C5D-9C68-CC0E925141AD
                      BCE0F304-7E89-482B-A081-134E1283F0C2
                      21C0B6DF-014D-4CC8-9D61-096F0DF6AB81
                      14435BF6-5E79-4C5F-988A-C62E10963B06
                      B80E3510-2504-43C8-B658-CB64A0CE0DBD
                      84F5D421-82FC-45BA-B35D-A08F010EF932
                      979461CF-0347-4129-929C-508076E0C6EB
                      EF2ECAA9-8125-4C89-9644-5E92D7602C11
                      BB348C85-FA25-49C6-84F9-622DE4D34916
                      1A7990EC-87D8-4A92-810F-A6A95B053078
                      B1E56148-0C2F-4985-B3B7-424486EF9A61
                      2D0CE1A2-0BA0-414B-B8D5-30B7B6FFAF0B
                      77E5B604-E250-4F0C-B2C0-B03E146A93BE
                      5E5122FA-00FD-459C-9D60-511B5A9847C2
                      """;

            if (ids.Contains(formUid.ConstructorArguments.FirstOrDefault().Value?.ToString()))
            {
                return true;
            }
        }

        if (CheckИсключения(projectData, type, exceptional))
        {
            return true;
        }

        if (CheckBaseTypes(projectData, exceptional, type)) return true;

        return false;
    }

    // Проверка базовых типов и интерфейсов рекурсивно
    private bool CheckBaseTypes(AnalyzerProjectData projectData, HashSet<string> exceptional, ITypeSymbol? bt)
    {
        if(bt == null)
        {
            return false;
        }

        if (bt.Interfaces.Any(e => CheckИсключения(projectData, e, exceptional)))
        {
            return true;
        }

        if (bt.GetAttributes().Any(a => CheckИсключения(projectData, a.AttributeClass, exceptional)))
        {
            return true;
        }

        return CheckBaseTypes(projectData, exceptional, bt.GetBaseType());
    }

    private bool CheckИсключения(AnalyzerProjectData projectData, ITypeSymbol? type, HashSet<string> exceptional)
    {
        if (type == null)
        {
            return false;
        }

        if (exceptional.Contains(type.Name))
        {
            return true;
        }

        var bt = type.GetBaseType();
        if (bt != null)
        {
            if (CheckИсключения(projectData, bt, exceptional))
            {
                projectData.AddUsed(type);
                return true;
            }
        }

        return false;
    }
}