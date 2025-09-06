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
