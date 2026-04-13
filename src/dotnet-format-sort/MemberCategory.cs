namespace DotnetFormatSort;

/// <summary>
/// Canonical ordering buckets for class/struct/record members, in sort order.
/// </summary>
public enum MemberCategory
{
    Constants = 0,
    StaticReadonlyFields = 1,
    StaticMutableFields = 2,
    StaticConstructor = 3,
    InstanceReadonlyFields = 4,
    InstanceMutableFields = 5,
    Constructors = 6,
    Finalizer = 7,
    Events = 8,
    Properties = 9,
    Indexers = 10,
    Operators = 11,
    Methods = 12,
    ExplicitInterfaceImplementations = 13,
    PartialMethods = 14,
    NestedTypes = 15,
}
