using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DotnetFormatSort.Tests;

/// <summary>
/// Table-driven tests for the member sorter.
///
/// Each test specifies an input C# source string and an expected output.
/// Running the sorter twice should produce the same output (idempotency).
/// </summary>
public class SorterTests
{
    // ------------------------------------------------------------------
    // Already sorted → untouched
    // ------------------------------------------------------------------

    [Fact]
    public void AlreadySorted_IsIdempotent()
    {
        const string source = """
            public class C
            {
                public const int MaxValue = 100;
                private readonly int _id;
                public C(int id) { _id = id; }
                public int Id => _id;
                public void DoWork() { }
            }
            """;

        AssertSort(source, source);
    }

    // ------------------------------------------------------------------
    // Constants first
    // ------------------------------------------------------------------

    [Fact]
    public void Constants_MovedFirst()
    {
        const string input = """
            public class C
            {
                private int _field;
                public const int Max = 10;
            }
            """;

        const string expected = """
            public class C
            {
                public const int Max = 10;
                private int _field;
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Fields: static readonly > static mutable > instance readonly > instance mutable
    // ------------------------------------------------------------------

    [Fact]
    public void Fields_OrderedCorrectly()
    {
        const string input = """
            public class C
            {
                private int _mutable;
                private readonly int _readonly;
                private static int _staticMutable;
                private static readonly int _staticReadonly;
            }
            """;

        const string expected = """
            public class C
            {
                private static readonly int _staticReadonly;
                private static int _staticMutable;
                private readonly int _readonly;
                private int _mutable;
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Static constructor before instance constructors
    // ------------------------------------------------------------------

    [Fact]
    public void StaticConstructor_BeforeInstanceConstructors()
    {
        const string input = """
            public class C
            {
                public C() { }
                static C() { }
            }
            """;

        const string expected = """
            public class C
            {
                static C() { }
                public C() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Constructor access modifier ordering: public → internal → protected → private
    // ------------------------------------------------------------------

    [Fact]
    public void Constructors_OrderedByAccessModifier()
    {
        const string input = """
            public class C
            {
                private C(string s) { }
                protected C(int i) { }
                internal C(double d) { }
                public C() { }
            }
            """;

        const string expected = """
            public class C
            {
                public C() { }
                internal C(double d) { }
                protected C(int i) { }
                private C(string s) { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Finalizer after constructors
    // ------------------------------------------------------------------

    [Fact]
    public void Finalizer_AfterConstructors()
    {
        const string input = """
            public class C
            {
                ~C() { }
                public C() { }
            }
            """;

        const string expected = """
            public class C
            {
                public C() { }
                ~C() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Events before properties
    // ------------------------------------------------------------------

    [Fact]
    public void Events_BeforeProperties()
    {
        const string input = """
            public class C
            {
                public int Value { get; set; }
                public event EventHandler? Changed;
            }
            """;

        const string expected = """
            public class C
            {
                public event EventHandler? Changed;
                public int Value { get; set; }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Properties: public → internal → protected → private; static before instance
    // ------------------------------------------------------------------

    [Fact]
    public void Properties_OrderedByAccessThenStaticFirst()
    {
        const string input = """
            public class C
            {
                private int Priv { get; }
                protected int Prot { get; }
                internal static int StatInternal { get; }
                public int Inst { get; }
                public static int StatPub { get; }
            }
            """;

        const string expected = """
            public class C
            {
                public static int StatPub { get; }
                public int Inst { get; }
                internal static int StatInternal { get; }
                protected int Prot { get; }
                private int Priv { get; }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Indexers
    // ------------------------------------------------------------------

    [Fact]
    public void Indexer_AfterProperties()
    {
        const string input = """
            public class C
            {
                private int[] _arr = [];
                public int this[int i] => _arr[i];
                public int Count => _arr.Length;
            }
            """;

        const string expected = """
            public class C
            {
                private int[] _arr = [];
                public int Count => _arr.Length;
                public int this[int i] => _arr[i];
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Operators before methods
    // ------------------------------------------------------------------

    [Fact]
    public void Operators_BeforeMethods()
    {
        const string input = """
            public class C
            {
                public void Work() { }
                public static C operator +(C a, C b) => new C();
            }
            """;

        const string expected = """
            public class C
            {
                public static C operator +(C a, C b) => new C();
                public void Work() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Methods: public → internal → protected → private; static before instance
    // ------------------------------------------------------------------

    [Fact]
    public void Methods_OrderedByAccessThenStaticFirst()
    {
        const string input = """
            public class C
            {
                private void PrivInst() { }
                public void PubInst() { }
                protected void ProtInst() { }
                public static void PubStatic() { }
            }
            """;

        const string expected = """
            public class C
            {
                public static void PubStatic() { }
                public void PubInst() { }
                protected void ProtInst() { }
                private void PrivInst() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Explicit interface implementations after regular methods
    // ------------------------------------------------------------------

    [Fact]
    public void ExplicitInterfaceImpl_AfterMethods()
    {
        const string input = """
            public class C : IDisposable
            {
                void IDisposable.Dispose() { }
                public void Work() { }
            }
            """;

        const string expected = """
            public class C : IDisposable
            {
                public void Work() { }
                void IDisposable.Dispose() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Partial method declarations
    // ------------------------------------------------------------------

    [Fact]
    public void PartialMethods_AfterExplicitInterfaceImpls()
    {
        const string input = """
            public partial class C
            {
                partial void OnChanged();
                void IDisposable.Dispose() { }
                public void Work() { }
            }
            """;

        const string expected = """
            public partial class C
            {
                public void Work() { }
                void IDisposable.Dispose() { }
                partial void OnChanged();
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Nested types last
    // ------------------------------------------------------------------

    [Fact]
    public void NestedTypes_Last()
    {
        const string input = """
            public class Outer
            {
                public void Method() { }
                public class Inner { }
                public int Prop { get; }
            }
            """;

        const string expected = """
            public class Outer
            {
                public int Prop { get; }
                public void Method() { }
                public class Inner { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Trivia preservation: XML doc comments stay with their member
    // ------------------------------------------------------------------

    [Fact]
    public void XmlDocComments_PreservedWithMember()
    {
        const string input = """
            public class C
            {
                /// <summary>A method.</summary>
                public void Work() { }
                /// <summary>A field.</summary>
                private int _x;
            }
            """;

        const string expected = """
            public class C
            {
                /// <summary>A field.</summary>
                private int _x;
                /// <summary>A method.</summary>
                public void Work() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Trivia preservation: blank lines between members preserved
    // ------------------------------------------------------------------

    [Fact]
    public void BlankLinesBetweenMembers_Preserved()
    {
        // The blank line above Work() is part of its leading trivia;
        // after reordering it travels with the member.
        const string input = """
            public class C
            {
                public void Work() { }

                private int _x;
            }
            """;

        // After sort: _x first, then Work. The blank line that was above Work
        // stays in Work's leading trivia, so it appears above Work in output.
        const string expected = """
            public class C
            {
                private int _x;

                public void Work() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Recursive: nested types are also sorted
    // ------------------------------------------------------------------

    [Fact]
    public void NestedTypes_SortedRecursively()
    {
        const string input = """
            public class Outer
            {
                public class Inner
                {
                    public void Method() { }
                    private int _field;
                }
            }
            """;

        const string expected = """
            public class Outer
            {
                public class Inner
                {
                    private int _field;
                    public void Method() { }
                }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Structs and records
    // ------------------------------------------------------------------

    [Fact]
    public void Struct_MembersAreSorted()
    {
        const string input = """
            public struct S
            {
                public void Work() { }
                public int Value;
            }
            """;

        const string expected = """
            public struct S
            {
                public int Value;
                public void Work() { }
            }
            """;

        AssertSort(input, expected);
    }

    [Fact]
    public void Record_MembersAreSorted()
    {
        const string input = """
            public record R
            {
                public void Work() { }
                private int _x;
            }
            """;

        const string expected = """
            public record R
            {
                private int _x;
                public void Work() { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Full category ordering in one class
    // ------------------------------------------------------------------

    [Fact]
    public void AllCategories_CorrectOrder()
    {
        const string input = """
            public class C : IDisposable
            {
                public void NormalMethod() { }
                void IDisposable.Dispose() { }
                public static C operator +(C a, C b) => new C();
                public int this[int i] => 0;
                public event EventHandler? E;
                ~C() { }
                public C() { }
                static C() { }
                private int _mutable;
                private readonly int _readonly;
                private static int _sm;
                private static readonly int _sr;
                public const int K = 1;
                public int Prop { get; }
                public class Nested { }
            }
            """;

        const string expected = """
            public class C : IDisposable
            {
                public const int K = 1;
                private static readonly int _sr;
                private static int _sm;
                static C() { }
                private readonly int _readonly;
                private int _mutable;
                public C() { }
                ~C() { }
                public event EventHandler? E;
                public int Prop { get; }
                public int this[int i] => 0;
                public static C operator +(C a, C b) => new C();
                public void NormalMethod() { }
                void IDisposable.Dispose() { }
                public class Nested { }
            }
            """;

        AssertSort(input, expected);
    }

    // ------------------------------------------------------------------
    // Helper
    // ------------------------------------------------------------------

    private static void AssertSort(string input, string expected)
    {
        var result = Sorter.Sort(input);
        Assert.Equal(NormalizeLineEndings(expected), NormalizeLineEndings(result));

        // Idempotency: running again must not change the output.
        var result2 = Sorter.Sort(result);
        Assert.Equal(NormalizeLineEndings(result), NormalizeLineEndings(result2));
    }

    private static string NormalizeLineEndings(string s) =>
        s.Replace("\r\n", "\n").Replace("\r", "\n");
}

// ------------------------------------------------------------------
// MemberClassifier unit tests
// ------------------------------------------------------------------

public class MemberClassifierTests
{
    [Theory]
    [InlineData("public const int X = 1;", MemberCategory.Constants)]
    [InlineData("private static readonly int X = 1;", MemberCategory.StaticReadonlyFields)]
    [InlineData("private static int X;", MemberCategory.StaticMutableFields)]
    [InlineData("private readonly int X;", MemberCategory.InstanceReadonlyFields)]
    [InlineData("private int X;", MemberCategory.InstanceMutableFields)]
    [InlineData("public void M() { }", MemberCategory.Methods)]
    [InlineData("public int P { get; }", MemberCategory.Properties)]
    public void GetCategory_ReturnsCorrectCategory(string memberSource, MemberCategory expected)
    {
        var member = ParseMember(memberSource);
        Assert.Equal(expected, MemberClassifier.GetCategory(member));
    }

    private static MemberDeclarationSyntax ParseMember(string memberSource)
    {
        var classSource = $"class C {{ {memberSource} }}";
        var tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(classSource);
        var root = (CompilationUnitSyntax)tree.GetRoot();
        var cls = (ClassDeclarationSyntax)root.Members[0];
        return cls.Members[0];
    }
}

// ------------------------------------------------------------------
// #region block sorting tests
// ------------------------------------------------------------------

public class RegionSortingTests
{
    [Fact]
    public void Region_SortedByFirstMemberCategory()
    {
        // The #region wraps a constant — so the block sorts as Constants (cat 0).
        // Method() is the first member in source but sorts after the region.
        // #endregion is at end of class (before closing brace), so no trivia problem.
        const string input = """
            public class C
            {
                public void Method() { }

                #region Constants
                public const int K = 1;
                #endregion
            }
            """;

        const string expected = """
            public class C
            {
                #region Constants
                public const int K = 1;

                public void Method() { }
                #endregion
            }
            """;

        AssertSort(input, expected);
    }

    [Fact]
    public void Region_TreatedAsAtomicUnit()
    {
        // Members inside a region keep their original relative order.
        const string input = """
            public class C
            {
                public void A() { }

                #region Helpers
                public void Z() { }
                public void Y() { }
                #endregion
            }
            """;

        // Both A() and the region are Methods — stable sort keeps region last (original index).
        const string expected = """
            public class C
            {
                public void A() { }

                #region Helpers
                public void Z() { }
                public void Y() { }
                #endregion
            }
            """;

        AssertSort(input, expected);
    }

    private static void AssertSort(string input, string expected)
    {
        var result = Sorter.Sort(input);
        Assert.Equal(Normalize(expected), Normalize(result));
        // Idempotency
        Assert.Equal(Normalize(result), Normalize(Sorter.Sort(result)));
    }

    private static string Normalize(string s) => s.Replace("\r\n", "\n").Replace("\r", "\n");
}

// ------------------------------------------------------------------
// CsharpierIgnore tests
// ------------------------------------------------------------------

public class CsharpierIgnoreTests
{
    [Fact]
    public void NoIgnoreFile_NothingIgnored()
    {
        var root = TempDir();
        var ignore = CsharpierIgnore.Load(root);
        Assert.False(ignore.IsIgnored(Path.Combine(root, "Foo.cs")));
    }

    [Fact]
    public void LiteralFilePath_IsIgnored()
    {
        var root = TempDir();
        var ignore = WriteIgnoreFile(root, "src/Foo.cs");
        Assert.True(ignore.IsIgnored(Path.Combine(root, "src", "Foo.cs")));
        Assert.False(ignore.IsIgnored(Path.Combine(root, "src", "Bar.cs")));
    }

    [Fact]
    public void DirectoryPattern_IgnoresAllFilesInside()
    {
        var root = TempDir();
        var ignore = WriteIgnoreFile(root, "reference/");
        Assert.True(ignore.IsIgnored(Path.Combine(root, "reference", "Foo.cs")));
        Assert.False(ignore.IsIgnored(Path.Combine(root, "src", "Foo.cs")));
    }

    [Fact]
    public void WildcardPattern_MatchesByExtension()
    {
        var root = TempDir();
        var ignore = WriteIgnoreFile(root, "*.generated.cs");
        Assert.True(ignore.IsIgnored(Path.Combine(root, "Foo.generated.cs")));
        Assert.True(ignore.IsIgnored(Path.Combine(root, "src", "Bar.generated.cs")));
        Assert.False(ignore.IsIgnored(Path.Combine(root, "src", "Bar.cs")));
    }

    [Fact]
    public void CommentLines_Ignored()
    {
        var root = TempDir();
        var ignore = WriteIgnoreFile(root, "# this is a comment\nsrc/Foo.cs");
        Assert.True(ignore.IsIgnored(Path.Combine(root, "src", "Foo.cs")));
        Assert.False(ignore.IsIgnored(Path.Combine(root, "src", "Bar.cs")));
    }

    [Fact]
    public void Load_WalksUpToFindIgnoreFile()
    {
        var root = TempDir();
        var sub = Path.Combine(root, "a", "b");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(root, ".csharpierignore"), "Excluded.cs");

        // Load from the deep subdirectory — should find the file at root.
        var ignore = CsharpierIgnore.Load(sub);
        Assert.True(ignore.IsIgnored(Path.Combine(root, "Excluded.cs")));
    }

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static CsharpierIgnore WriteIgnoreFile(string root, string content)
    {
        File.WriteAllText(Path.Combine(root, ".csharpierignore"), content);
        return CsharpierIgnore.Load(root);
    }
}
