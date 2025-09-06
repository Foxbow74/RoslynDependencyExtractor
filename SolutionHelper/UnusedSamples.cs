namespace SolutionHelper;

public class DummyMemberSampleClass
{
    public int UnusedField;
    public int UnusedProperty { get; set; }
    public void UnusedMethod() { }
}

public struct DummyMemberSampleStruct
{
    public int UnusedField;
    public int UnusedProperty { get; set; }
    public void UnusedMethod() { }
}

public record DummyMemberSampleRecord
{
    public int UnusedField;
    public int UnusedProperty { get; init; }
    public void UnusedMethod() { }
}

public interface IDummySampleInterface
{
    int UnusedProperty { get; }
    void UnusedMethod();
}

public enum DummySampleEnum
{
    One
}

public delegate void DummySampleDelegate();

public static class DummyStaticUtilities
{
    public static bool DummyStaticMethod() => true;
}

public class DummySampleClass
{
    public bool DummySampleMethod() => true;
}

public class UniteAllDummies
{
    public DummyMemberSampleClass DummyMemberSampleClass { get; set; } = new();
    public DummyMemberSampleStruct DummyMemberSampleStruct { get; set; }
    public DummyMemberSampleRecord DummyMemberSampleRecord { get; set; } = new();
    public IDummySampleInterface? IDummySampleInterface { get; set; }
    public DummySampleEnum DummySampleEnum { get; set; }
    public DummySampleDelegate? DummySampleDelegate { get; set; }
}
