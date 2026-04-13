using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DotnetFormatSort;

/// <summary>
/// Maps a <see cref="MemberDeclarationSyntax"/> to its <see cref="MemberCategory"/>
/// and secondary sort keys (access modifier rank, static-before-instance).
/// </summary>
public static class MemberClassifier
{
    // -----------------------------------------------------------------------
    // Public API
    // -----------------------------------------------------------------------

    public static MemberCategory GetCategory(MemberDeclarationSyntax member)
    {
        return member switch
        {
            // Nested types first – check before field/method so enums etc. are caught
            TypeDeclarationSyntax => MemberCategory.NestedTypes,
            EnumDeclarationSyntax or DelegateDeclarationSyntax => MemberCategory.NestedTypes,

            FieldDeclarationSyntax field => ClassifyField(field),
            ConstructorDeclarationSyntax ctor => ClassifyConstructor(ctor),
            DestructorDeclarationSyntax => MemberCategory.Finalizer,
            EventFieldDeclarationSyntax => MemberCategory.Events,
            EventDeclarationSyntax => MemberCategory.Events,
            PropertyDeclarationSyntax prop => ClassifyProperty(prop),
            IndexerDeclarationSyntax => MemberCategory.Indexers,
            OperatorDeclarationSyntax => MemberCategory.Operators,
            ConversionOperatorDeclarationSyntax => MemberCategory.Operators,
            MethodDeclarationSyntax method => ClassifyMethod(method),
            _ => MemberCategory.Methods, // fallback
        };
    }

    /// <summary>
    /// Returns a secondary sort key: (accessRank, isInstance).
    /// Lower accessRank = higher visibility = sorted first.
    /// isInstance: false (0) = static comes before instance (1).
    /// </summary>
    public static (int AccessRank, int IsInstance) GetSecondaryKey(MemberDeclarationSyntax member)
    {
        var modifiers = member.Modifiers;
        var accessRank = GetAccessRank(modifiers);
        var isInstance = IsStatic(modifiers) ? 0 : 1;
        return (accessRank, isInstance);
    }

    // -----------------------------------------------------------------------
    // Field classification
    // -----------------------------------------------------------------------

    private static MemberCategory ClassifyField(FieldDeclarationSyntax field)
    {
        var mods = field.Modifiers;
        var isConst = mods.Any(SyntaxKind.ConstKeyword);
        var isStatic = mods.Any(SyntaxKind.StaticKeyword);
        var isReadonly = mods.Any(SyntaxKind.ReadOnlyKeyword);

        if (isConst)
            return MemberCategory.Constants;

        return isStatic switch
        {
            true when isReadonly => MemberCategory.StaticReadonlyFields,
            true => MemberCategory.StaticMutableFields,
            _ => isReadonly
                ? MemberCategory.InstanceReadonlyFields
                : MemberCategory.InstanceMutableFields,
        };
    }

    // -----------------------------------------------------------------------
    // Constructor classification
    // -----------------------------------------------------------------------

    private static MemberCategory ClassifyConstructor(ConstructorDeclarationSyntax ctor)
    {
        if (ctor.Modifiers.Any(SyntaxKind.StaticKeyword))
            return MemberCategory.StaticConstructor;
        return MemberCategory.Constructors;
    }

    // -----------------------------------------------------------------------
    // Property classification
    // -----------------------------------------------------------------------

    private static MemberCategory ClassifyProperty(PropertyDeclarationSyntax prop)
    {
        // Explicit interface implementations have a non-null ExplicitInterfaceSpecifier
        if (prop.ExplicitInterfaceSpecifier is not null)
            return MemberCategory.ExplicitInterfaceImplementations;
        return MemberCategory.Properties;
    }

    // -----------------------------------------------------------------------
    // Method classification
    // -----------------------------------------------------------------------

    private static MemberCategory ClassifyMethod(MethodDeclarationSyntax method)
    {
        // Explicit interface implementations
        if (method.ExplicitInterfaceSpecifier is not null)
            return MemberCategory.ExplicitInterfaceImplementations;

        // Partial method declarations (declaration part has no-body)
        return method.Modifiers.Any(SyntaxKind.PartialKeyword)
            ? MemberCategory.PartialMethods
            : MemberCategory.Methods;
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    private static int GetAccessRank(SyntaxTokenList modifiers)
    {
        // public=0, internal=1, protected internal=2, protected=3, private protected=4, private=5
        var isPublic = modifiers.Any(SyntaxKind.PublicKeyword);
        var isInternal = modifiers.Any(SyntaxKind.InternalKeyword);
        var isProtected = modifiers.Any(SyntaxKind.ProtectedKeyword);
        var isPrivate = modifiers.Any(SyntaxKind.PrivateKeyword);

        if (isPublic)
            return 0;
        return isInternal switch
        {
            true when isProtected =>
                2 // protected internal
            ,
            true => 1,
            _ => isProtected switch
            {
                true when isPrivate =>
                    4 // private protected
                ,
                true => 3,
                _ => 5, // default (implicit private for class members)
            },
        };
    }

    private static bool IsStatic(SyntaxTokenList modifiers) =>
        modifiers.Any(SyntaxKind.StaticKeyword);
}
