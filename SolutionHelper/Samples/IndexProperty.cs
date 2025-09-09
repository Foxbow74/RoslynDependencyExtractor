namespace SolutionHelper.Samples;

public class IndexProperty : AbstractIndexProperty
{
    private readonly Dictionary<string, string> _values = new();

    public override string this[string key]
    {
        get => _values[key];
        set => _values[key] = value;
    }
}