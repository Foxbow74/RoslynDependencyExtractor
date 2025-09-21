using System.Diagnostics;

namespace SolutionHelper.Samples;

[DebuggerDisplay("{" + nameof(DebuggerDisplayMethod) + "()}")]
public class DummyMemberSampleClass
{
    public int UnusedField;
    public int UnusedProperty { get; set; }
    public void UnusedMethod() { }

    public string DebuggerDisplayMethod()
    {
        return $"ABC";
    }
}