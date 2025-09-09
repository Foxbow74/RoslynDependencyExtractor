using System.Diagnostics;

namespace SolutionHelper.Samples;

public class DummyContainer
{
    public DummyMemberSampleClass DummyMemberSampleClass { get; set; } = new();
    public DummyMemberSampleStruct DummyMemberSampleStruct { get; set; }
    public DummyMemberSampleRecord DummyMemberSampleRecord { get; set; } = new();
    public IDummySampleInterface? IDummySampleInterface { get; set; }
    public DummySampleEnum DummySampleEnum { get; set; }
    public DummySampleDelegate? DummySampleDelegate { get; set; }

    public DummyContainer()
    {
        var t = nameof(DependencyObj.Dep);

        var j = new IndexProperty();
        Debug.WriteLine(j["a"]);
    }
}

