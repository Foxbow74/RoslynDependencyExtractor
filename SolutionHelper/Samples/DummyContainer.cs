using System.Diagnostics;
using System.Reflection;

namespace SolutionHelper.Samples;

public class DummyContainer
{
    public DummyMemberSampleClass DummyMemberSampleClassProperty { get; set; } = new();
    public DummyMemberSampleStruct DummyMemberSampleStructProperty { get; set; }
    public DummyMemberSampleRecord DummyMemberSampleRecordProperty { get; set; } = new();
    public IDummySampleInterface? DummySampleInterfaceProperty { get; set; }
    public DummySampleEnum DummySampleEnumProperty { get; set; }
    public DummySampleDelegate? DummySampleDelegateProperty { get; set; }
    public CollectByAttribute CollectByAttribute { get; set; }

    public DummyContainer()
    {
        var t = nameof(DependencyObj.Dep);

        var j = new IndexProperty();
        Debug.WriteLine(j["a"]);
    }

    [UsedImplicitly]
    public void Ui()
    {

    }
}

[UsedImplicitly]
public class CollectByAttribute
{
    public static readonly MemberInfo[] Members;

    static CollectByAttribute()
    {
        Members = typeof(CollectByAttribute)
            .GetMembers(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetCustomAttribute<UseMemberAttribute>() != null).ToArray();
    }

    [UseMember]
    public string UsedField;

    [UseMember]
    public string UsedProperty { get; set; }

    [UseMember]
    public string UsedMethod()
    {
        throw new NotImplementedException();
    }

    [UnuseMember]
    public string UnusedField;

    [UnuseMember]
    public string UnusedProperty { get; set; }

    [UnuseMember]
    public string UnusedMethod()
    {
        throw new NotImplementedException();
    }

}

[AttributeUsage(AttributeTargets.All)]
public sealed class UseMemberAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.All)]
public sealed class UnuseMemberAttribute : Attribute
{
}

public class UsedImplicitlyAttribute: Attribute
{

}
