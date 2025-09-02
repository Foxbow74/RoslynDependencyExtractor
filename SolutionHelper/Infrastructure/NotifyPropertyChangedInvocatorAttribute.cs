using System.Diagnostics.CodeAnalysis;

namespace SolutionHelper.Infrastructure;

[AttributeUsage(AttributeTargets.Method)]
public sealed class NotifyPropertyChangedInvocatorAttribute : Attribute
{
    public NotifyPropertyChangedInvocatorAttribute()
    {
    }

    public NotifyPropertyChangedInvocatorAttribute([NotNull] string parameterName)
    {
        ParameterName = parameterName;
    }

    public string ParameterName { get; }
}