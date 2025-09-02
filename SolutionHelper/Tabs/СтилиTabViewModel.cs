using SolutionHelper.Infrastructure;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Path = System.IO.Path;

namespace SolutionHelper.Tabs;

internal class СтилиTabViewModel : AbstractWorkTabViewModel
{
    private readonly HashSet<string> _keys = [];

    public СтилиTabViewModel(WorkspaceViewModel workspaceViewModel, List<WorkspaceViewModel> workspaceViewModels) : base(workspaceViewModel)
    {
        WorkspaceViewModels = workspaceViewModels.Where(e => e != WorkspaceViewModel).ToList();
    }

    protected override async Task ExecuteAsync(IProgress<string> progress)
    {
        StringBuilder other = new();

        HashSet<string> problems = new();

        Dictionary<string, int> usedKeys = [];

        var keyToFiles = new Dictionary<string, List<string>>();

        var solution = WorkspaceViewModel.Workspace.CurrentSolution;
        progress.Report("Load solution " + solution.FilePath);
        await Task.Yield();

        foreach (var project in solution.Projects)
        {
            foreach (var (content, fileName) in project.FilePath!.FindAllXamlFiles(project.MetadataReferences, true))
            {
                foreach (var key in ExtractKeysFromXaml(content))
                {
                    _keys.Add(key);
                    if (!keyToFiles.TryGetValue(key, out var files))
                    {
                        files = new List<string>();
                        keyToFiles[key] = files;
                    }
                    files.Add(fileName);
                }
                progress.Report($"Processed XAML file: {fileName}");
                await Task.Yield();
            }
        }

        // Использования в XAML (как и было)
        foreach (var project in solution.Projects)
        {
            foreach (var (content, fileName) in project.FilePath!.FindAllXamlFiles(project.MetadataReferences))
            {
                foreach (var key in FindUsedResourceKeysInXaml(content))
                {
                    if (_keys.Contains(key))
                    {
                        if (!usedKeys.TryAdd(key, 1))
                            usedKeys[key]++;
                    }
                    else
                    {
                        // Если ключ не найден в _keys, выводим предупреждение, мы не все ключи нашли
                        problems.Add(key);
                    }
                }
                progress.Report($"Checked usages in XAML: {fileName}");
                await Task.Yield();
            }

        }

        void CheckConsts(string s, string prefix)
        {
            foreach (var key in s.Split(['\r', '\n', ',', ' '], StringSplitOptions.RemoveEmptyEntries))
            {
                if (_keys.Contains(key))
                {
                    if (!usedKeys.TryAdd(key, 1))
                        usedKeys[key]++;
                }
                else
                {
                    problems.Add($"{prefix}\t{key}");
                }
            }
        }

        CheckConsts(_spcategories, "sp");
        CheckConsts(_spsubsystems, "sp");
        CheckConsts(_pk8categories, "pk8");
        CheckConsts(_pk8subsystems, "pk8");
        CheckConsts(_images, "img");

        // ▶ ДОБАВЛЕНО: Использования в .cs (основное решение)
        foreach (var project in solution.Projects)
        {
            var projDir = Path.GetDirectoryName(project.FilePath);
            foreach (var cs in FindAllCsFiles(projDir))
            {
                foreach (var key in FindUsedResourceKeysInCs(cs))
                {
                    if (_keys.Contains(key))
                    {
                        if (!usedKeys.TryAdd(key, 1))
                            usedKeys[key]++;
                    }
                }
                progress.Report($"Checked usages in CS: {cs}");
                await Task.Yield();
            }
        }

        // Дополнительные воркспейсы
        foreach (var model in WorkspaceViewModels)
        {
            var addSolution = model.Workspace.CurrentSolution;

            // XAML
            foreach (var project in addSolution.Projects)
            {
                foreach (var (content, fileName) in project.FilePath!.FindAllXamlFiles(project.MetadataReferences))
                {
                    foreach (var key in FindUsedResourceKeysInXaml(content))
                    {
                        if (_keys.Contains(key))
                        {
                            if (!usedKeys.TryAdd(key, 1))
                            {
                                usedKeys[key]++;
                            }
                            else
                            {
                                other.AppendLine($" - только в {Path.GetFileName(addSolution.FilePath)} : {key}");
                            }
                        }
                    }

                    progress.Report($"Checked usages in XAML: {fileName}");
                    await Task.Yield();
                }
            }

            // ▶ ДОБАВЛЕНО: .cs в дополнительных воркспейсах
            foreach (var project in addSolution.Projects)
            {
                var projDir = Path.GetDirectoryName(project.FilePath);
                foreach (var cs in FindAllCsFiles(projDir))
                {
                    foreach (var key in FindUsedResourceKeysInCs(cs))
                    {
                        if (_keys.Contains(key))
                        {
                            if (!usedKeys.TryAdd(key, 1))
                                usedKeys[key]++;
                        }
                    }

                    progress.Report($"Checked usages in CS: {cs}");
                    await Task.Yield();
                }
            }
        }

        foreach (var used in usedKeys.Keys.ToList())
        {
            foreach (var key in _keys.Where(e=>string.Compare(e,used,StringComparison.InvariantCultureIgnoreCase)==0).ToList())
            {
                _keys.Remove(key);
                usedKeys.Remove(key);
                keyToFiles.Remove(key);
            }
        }

        var lst = keyToFiles.SelectMany(e => e.Value).GroupBy(e => e).OrderByDescending(e => e.Count()).Select(e => e.Key).ToList();

        HashSet<string> reported = [];
        StringBuilder result = new();
        var cnt = 10;
        foreach (var file in lst)
        {
            if (file.Contains("FontAwesomeIconNames")) continue;
            if (cnt-- == 0) break;

            var keys = keyToFiles.Where(e => e.Value.Contains(file)).Select(e => e.Key).OrderBy(s => s).Except(reported).ToList();

            result.AppendLine($"{Environment.NewLine}Файл: {WorkspaceViewModel.GetRelativePath(file)} ({keys.Count})");
            foreach (var key in keys)
            {
                reported.Add(key);
                result.AppendLine($"x:Key=\"{key}\"");
            }
        }

        result.AppendLine(".");
        result.AppendLine();

        foreach (var problem in problems)
        {
            result.AppendLine("Несуществующий ключ " + problem);
        }

        result.AppendLine();

        result.AppendLine(other.ToString());

        progress.Report(result.ToString());
    }

    public static IEnumerable<string> ExtractKeysFromXaml(string content)
    {
        // Удаляем все XML-комментарии <!-- ... -->
        var uncommentedContent = Regex.Replace(content, @"<!--(.*?)-->", "", RegexOptions.Singleline);

        var doc = XDocument.Parse(uncommentedContent);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        //XNamespace kts = "http://schemas.katharsis.ru/2010/presentation";
   
        foreach (var element in doc.Descendants())
        {
            var key = element.Attribute(x + "Key");
            
            if(key==null) continue;

            if (key.Value.Contains(":Type "))
            {
                var tt = element.Attribute("TargetType");
                if (tt != null)
                {
                    if (key.Value.Contains(tt.Value))
                    {
                        continue;
                    }
                }
            }

            yield return key.Value;
        }
    }

    // как было, для XAML
    private static readonly Regex _staticOrDynamicRegex = new(@"\{(?:Static|Dynamic)Resource\s+(\w+)\}", RegexOptions.Compiled);

    public static IEnumerable<string> FindUsedResourceKeysInXaml(string content)
    {
        // Удаляем все XML-комментарии <!-- ... -->
        content = Regex.Replace(content, @"<!--.*?-->", "", RegexOptions.Singleline);

        var matches = _staticOrDynamicRegex.Matches(content);

        return matches
            .Select(m => m.Groups[1].Value)
            .Where(key => !string.IsNullOrWhiteSpace(key));
    }

    // ▶ ДОБАВЛЕНО: поиск в .cs

    private static readonly Regex _csFindOrTryFindRegex =
        new(@"\.(?:TryFindResource|FindResource)\s*\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);

    private static readonly Regex _csSetResourceReferenceRegex =
        new(@"\.SetResourceReference\s*\(\s*[^,]+,\s*""([^""]+)""\s*\)", RegexOptions.Compiled);

    private static readonly Regex _csResourcesIndexerRegex =
        new(@"\.Resources\s*\[\s*""([^""]+)""\s*\]", RegexOptions.Compiled);

    private static readonly Regex _csComponentResourceKeyRegex =
        new(@"new\s+ComponentResourceKey\s*\(\s*[^,]+,\s*""([^""]+)""\s*\)", RegexOptions.Compiled);

    public static IEnumerable<string> FindUsedResourceKeysInCs(string csFilePath)
    {
        var content = File.ReadAllText(csFilePath);

        // Грубо убираем // и /* */ комментарии, чтобы не ловить ложные срабатывания
        content = Regex.Replace(content, @"//.*?$", "", RegexOptions.Multiline);
        content = Regex.Replace(content, @"/\*.*?\*/", "", RegexOptions.Singleline);

        IEnumerable<string> Grab(Regex rx) => rx.Matches(content).Select(m => m.Groups[1].Value);

        var keys = Grab(_csFindOrTryFindRegex)
            .Concat(Grab(_csSetResourceReferenceRegex))
            .Concat(Grab(_csResourcesIndexerRegex))
            .Concat(Grab(_csComponentResourceKeyRegex))
            .Where(k => !string.IsNullOrWhiteSpace(k));

        // String constants (single-line, <= 100 chars)
        var stringConstRegex = new Regex("\"([^\"]{1,100})\"", RegexOptions.Compiled);
        var stringConsts = stringConstRegex.Matches(content)
            .Select(m => m.Groups[1].Value)
            .Where(s => !s.Contains('\n') && !s.Contains('\r') && s.Length <= 100);

        // nameof usages
        var nameofRegex = new Regex(@"nameof\s*\(\s*([A-Za-z_][A-Za-z0-9_]*)\s*\)", RegexOptions.Compiled);
        var nameofConsts = nameofRegex.Matches(content)
            .Select(m => m.Groups[1].Value)
            .Where(s => !string.IsNullOrWhiteSpace(s) && s.Length <= 100);

        return keys
            .Concat(stringConsts)
            .Concat(nameofConsts)
            .Distinct();
    }

    public static List<string> FindAllCsFiles(string directory)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Directory not found: {directory}");

        static bool ContainsSeg(string path, string seg)
        {
            var s = Path.DirectorySeparatorChar;
            return path.IndexOf($"{s}{seg}{s}", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        return Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(p => !IsGeneratedPath(p))
            .ToList();
    }

    public override string Title => "Стили";

    #region _categories
    private static string _spcategories = @"Category30,
Category16,
Category01,
Category02,
Category03,
Category04,
Category07,
Category05,
Category06,
Category08,
Category10,
Category11,
Category12,
Category27,
Category28,
Category18,
Category17,
Category25,
Category23,
Category21,
Category15,
Category24,
Category22,
Category26,
Category09,
Category13,
Category20,
Category45,
Category14,
Category19,
Category29,
Category42,
Category43,
Category23,
Category47,
Category39,
Category23,
Category44,
Category38,
Category46,
Category40,
Category13,
Category04,
Category07,
Category41,
Category37,
Category11,
Category48,
CategoryСертификатыFolder,
Category1170,
Category49,
Category50,
Category2355,
Category2150,
Category2410,
Category42,
Category43,
Category23,
Category42,
Category45,
Category01edu,
Category03,
Category12,
Category07,
CategoryDanger,
Category04,
CategoryQueue,
CategoryKindergarten,
CategoryInfo,
Category27,
CategoryQueue,
CategorySchool,
CategoryInfo,
CategoryQueue,
CategoryCollege,
CategoryInfo,
CategoryQueue,
CategoryAdditional_education,
CategoryInfo,
Category47,
Category16,
Category18,
Category17,
Category25,
Category23,
Category21,
Category15,
Category24,
Category22,
Category26,
Category19,
Category46,";
    private static string _pk8categories = @"CategoryCitizenMfc,
CategoryOrganizationElectronicDoc,
CategoryCitizenElectronicDoc,
CategoryCitizenReception,
CategoryCitizenOperation,
CategoryCitizenGroupOperation,
CategoryCitizenCards,
CategoryAdminPrint,
CategoryAdminUsers,
CategoryAdminFormat,
CategoryOrganizationContract,
CategoryHelpBook,
CategoryAdminReplication,
CategoryCitizenOrders,
CategoryOrganizationStudy,
CategoryOrganizationChina,
CategoryAdminReplicationSet,
CategoryOrganizationMeeting,
SubsystemPayment,
CategoryAdminHall,
CategoryAdminImport,
CategoryAdminReferences,
CategoryAdminSetting,
CategoryAdminMonitor,
CategoryOrganizationPhone,
CategoryOrganizationPlus,
SubsystemReporting,
CategoryOrganizationJob,
CategoryCitizenOut,
CategoryCitizenSpecialProgram,
CategoryCitizenServiceCards,
CategoryMaintenanceService,
CategoryOrganizationJobQuotas,
CategoryMaintenanceSupport,
CategoryReportingAnalytics,
CategoryReportingConfig,
CategoryAdminMobile,
CategoryReportingOlap,
CategoryAdminUpdates,
CategoryOrganizationCollectiveAgreements,
CategoryCitizenDisabledRehab ,
CategoryAdminSmev,
CategoryAdminAttestation,
CategoryReportingControl,
CategoryOrganizationSafety,
CategoryPaymentElectronicDoc,
CategoryCitizenCategoryAccounting,";

    private static string _spsubsystems = @"
SubsystemCitizen, SubsystemIcon_SubsystemCitizen, SubSystemIconSmall_SubsystemCitizen,
SubsystemOrganization, SubsystemIcon_SubsystemOrganization, SubSystemIconSmall_SubsystemOrganization,
SubsystemPayment, SubsystemIcon_SubsystemPayment, SubSystemIconSmall_SubsystemPayment,
SubsystemExchange, SubsystemIcon_SubsystemExchange, SubSystemIconSmall_SubsystemExchange,
SubsystemReporting, SubsystemIcon_SubsystemReporting, SubSystemIconSmall_SubsystemReporting,
SubsystemAdministration, SubsystemIcon_SubsystemAdministration, SubSystemIconSmall_SubsystemAdministration,
SubsystemInteragencyCooperation, SubsystemIcon_SubsystemInteragencyCooperation, SubSystemIconSmall_SubsystemInteragencyCooperation,
SubsystemHelp, SubsystemIcon_SubsystemHelp, SubSystemIconSmall_SubsystemHelp,
SubsystemCitizenEdu, SubsystemIcon_SubsystemCitizenEdu, SubSystemIconSmall_SubsystemCitizenEdu,
SubsystemGuardianship, SubsystemIcon_SubsystemGuardianship, SubSystemIconSmall_SubsystemGuardianship,
SubsystemPreschool_ed, SubsystemIcon_SubsystemPreschool_ed, SubSystemIconSmall_SubsystemPreschool_ed,
SubsystemSchool_ed, SubsystemIcon_SubsystemSchool_ed, SubSystemIconSmall_SubsystemSchool_ed,
SubsystemVocational_ed, SubsystemIcon_SubsystemVocational_ed, SubSystemIconSmall_SubsystemVocational_ed,
SubsystemAdditional_ed, SubsystemIcon_SubsystemAdditional_ed, SubSystemIconSmall_SubsystemAdditional_ed,
SubsystemExchange, SubsystemIcon_SubsystemExchange, SubSystemIconSmall_SubsystemExchange,
SubsystemAdministration, SubsystemIcon_SubsystemAdministration, SubSystemIconSmall_SubsystemAdministration,
SubsystemReporting, SubsystemIcon_SubsystemReporting, SubSystemIconSmall_SubsystemReporting,";

    private static string _pk8subsystems = @"
SubsystemIcon_SubsystemCitizen, SubSystemIconSmall_SubsystemCitizen,
SubsystemIcon_SubsystemOrganization, SubSystemIconSmall_SubsystemOrganization,
SubsystemIcon_SubsystemPayment, SubSystemIconSmall_SubsystemPayment,
SubsystemIcon_SubsystemReporting, SubSystemIconSmall_SubsystemReporting,
SubsystemIcon_SubsystemAdministration, SubSystemIconSmall_SubsystemAdministration,
SubsystemIcon_SubsystemHelp, SubSystemIconSmall_SubsystemHelp,";

    private static string _images = @"
imageNone,
imageInfo,
imageDebug,
imageError,
imageWarning,

imageArrowDownGreen,
imageArrowUpGreen,
imageEdit,
imageFavoriteAdd,
imageFavoriteDelete,
imageFolder,
imageFolderAdd,
imageFolderDelete,
imageFolderClosed,
imageGear,
imageStar,
imageStarRed,
imageMail,
imageMailWithAattachment,
imageIscoStatusNew,
imageIscoStatusInWork,
imageIscoStatusReady,
imageIscoStatusApproved,

imageIscoCheckResultNotChecked,
imageIscoCheckResultSuccess,
imageIscoCheckResultMinorError,
imageIscoCheckResultFatalError,

imagePinGreen,
imagePinRed,
imagePinGrey,

imagePersonBlue16,

        imageCheck16,
        imageFile16,
imageClock24,

        imageNetworkGray16,
        imageNetworkCheck16,
        imageNetworkError16,
        imageServer16,

        imageDoomBoy";

    #endregion
}
