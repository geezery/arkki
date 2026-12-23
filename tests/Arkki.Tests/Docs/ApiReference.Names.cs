using System.Reflection;
using System.Runtime.CompilerServices;

namespace Arkki.Tests;

/// <summary>Type names as C# writes them, and the documentation IDs the compiler gives members in the XML file.</summary>
internal static partial class ApiReference
{
    private static string Kind(Type t) =>
        t.IsEnum ? "enum"
        : t.IsInterface ? "interface"
        : typeof(Delegate).IsAssignableFrom(t) ? "delegate"
        : t.IsValueType ? (IsRecord(t) ? "record struct" : "struct")
        : IsRecord(t) ? "record"
        : t.IsAbstract && t.IsSealed ? "static class"
        : "class";

    private static bool IsRecord(Type t) => t.GetMethods().Any(m => m.Name == "PrintMembers" || m.Name == "<Clone>$")
        || t.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;

    /// <summary>The declaration line of a type: its modifiers, kind, name and what it derives from.</summary>
    private static string Declaration(Type t)
    {
        string kind = Kind(t);
        string modifiers = t.IsEnum || t.IsInterface || t.IsValueType || kind == "static class" ? "" : t.IsAbstract ? "abstract " : t.IsSealed ? "sealed " : "";
        if (t.IsValueType && !t.IsEnum && t.IsDefined(typeof(IsReadOnlyAttribute))) modifiers = "readonly ";
        var bases = new List<string>();
        if (t.BaseType is { } b && b != typeof(object) && b != typeof(ValueType) && b != typeof(Enum) && !typeof(Delegate).IsAssignableFrom(t))
            bases.Add(Friendly(b));
        if (t.IsEnum && Enum.GetUnderlyingType(t) != typeof(int)) bases.Add(Friendly(Enum.GetUnderlyingType(t)));
        foreach (Type i in t.GetInterfaces().Where(i => i.IsPublic && !(i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEquatable<>))).OrderBy(i => i.Name, StringComparer.Ordinal))
            if (t.BaseType is null || !t.BaseType.GetInterfaces().Contains(i)) bases.Add(Friendly(i));
        return $"public {modifiers}{kind} {TypeName(t)}" + (bases.Count > 0 ? " : " + string.Join(", ", bases) : "");
    }

    /// <summary>A type's name with its generic parameters and the types it is nested in: <c>TemplateResources.Named&lt;T&gt;</c>.</summary>
    private static string TypeName(Type t, bool bare = false)
    {
        string name = t.Name;
        int tick = name.IndexOf('`');
        if (tick >= 0) name = name[..tick];
        if (t.IsGenericTypeDefinition && !bare)
        {
            Type[] own = t.GetGenericArguments()[(t.DeclaringType?.GetGenericArguments().Length ?? 0)..];
            if (own.Length > 0) name += "<" + string.Join(", ", own.Select(a => a.Name)) + ">";
        }
        return t.DeclaringType is { } outer && !bare ? TypeName(outer) + "." + name : name;
    }

    /// <summary>What stands before a member's type: how it can be overridden, or that it is static.</summary>
    private static string Modifiers(Type t, MethodInfo m) =>
        m.IsStatic ? "static "
        : t.IsInterface ? ""
        : m.IsAbstract ? "abstract "
        : m.GetBaseDefinition() != m ? "override "
        : m.IsVirtual && !m.IsFinal ? "virtual "
        : "";

    /// <summary>An accessor as the declaration writes it; a protected one is shown where a class can be derived.</summary>
    private static string Accessor(Type t, MethodInfo? m, string word) =>
        m is null ? "" : m.IsPublic ? word + "; " : (m.IsFamily || m.IsFamilyOrAssembly) && !t.IsSealed ? $"protected {word}; " : "";

    /// <summary>A method's or constructor's signature, on one line or, when that is long, with one parameter to a line.</summary>
    private static string Call(string head, MethodBase m)
    {
        string[] parameters = [.. ParameterList(m.GetParameters())];
        if (m.IsDefined(typeof(ExtensionAttribute))) parameters[0] = "this " + parameters[0];
        string line = $"{head}({string.Join(", ", parameters)})";
        return line.Length <= SignatureWidth ? line : $"{head}(\n    {string.Join(",\n    ", parameters)})";
    }

    private static string Parameters(ParameterInfo[] ps) => string.Join(", ", ParameterList(ps));

    private static IEnumerable<string> ParameterList(ParameterInfo[] ps) => ps.Select(p =>
    {
        string modifier = p.IsOut ? "out " : p.ParameterType.IsByRef ? (p.IsIn ? "in " : "ref ") : "";
        if (p.GetCustomAttributes().Any(a => a.GetType().Name == "ParamArrayAttribute" || a.GetType().Name == "ParamCollectionAttribute")) modifier = "params " + modifier;
        Type type = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
        string text = $"{modifier}{Friendly(type, p)} {p.Name}";
        if (p.HasDefaultValue) text += " = " + Default(p.DefaultValue, type);
        return text;
    });

    private static string Default(object? value, Type type) => value switch
    {
        null => type.IsValueType && Nullable.GetUnderlyingType(type) is null ? "default" : "null",
        string s => $"\"{s}\"",
        bool b => b ? "true" : "false",
        char c => $"'{c}'",
        double d when double.IsPositiveInfinity(d) => "double.PositiveInfinity",
        double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        float f => f.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f",
        _ when type.IsEnum || Nullable.GetUnderlyingType(type)?.IsEnum == true =>
            $"{Friendly(Nullable.GetUnderlyingType(type) ?? type)}.{Enum.GetName(Nullable.GetUnderlyingType(type) ?? type, value)}",
        IFormattable n => n.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>A type as C# writes it: keywords, nullable marks, generic arguments and tuples.</summary>
    private static string Friendly(Type t, ICustomAttributeProvider? owner = null)
    {
        NullabilityInfo? info = owner switch
        {
            ParameterInfo p => Nullability.Create(p),
            PropertyInfo p => Nullability.Create(p),
            FieldInfo f => Nullability.Create(f),
            _ => null,
        };
        // The names of a tuple's elements, in the order the compiler keeps them: a tuple's own, then those inside it.
        var names = owner?.GetCustomAttributes(typeof(TupleElementNamesAttribute), false) is [TupleElementNamesAttribute a, ..]
            ? new Queue<string?>(a.TransformNames) : null;
        return Friendly(t, info, names);
    }

    private static readonly NullabilityInfoContext Nullability = new();

    private static string Friendly(Type t, NullabilityInfo? info, Queue<string?>? names)
    {
        if (t.IsByRef) t = t.GetElementType()!;
        if (Nullable.GetUnderlyingType(t) is { } inner) return Friendly(inner, null, names) + "?";
        string mark = info is { ReadState: NullabilityState.Nullable } && !t.IsValueType ? "?" : "";
        if (t.IsArray) return Friendly(t.GetElementType()!, info?.ElementType, names) + "[]" + mark;
        if (t.IsGenericParameter) return t.Name + mark;
        // An enum has the type code of the number it is kept in; it is written by its name.
        string? keyword = t.IsEnum ? null : Type.GetTypeCode(t) switch
        {
            TypeCode.Boolean => "bool", TypeCode.Byte => "byte", TypeCode.SByte => "sbyte", TypeCode.Char => "char",
            TypeCode.Int16 => "short", TypeCode.UInt16 => "ushort", TypeCode.Int32 => "int", TypeCode.UInt32 => "uint",
            TypeCode.Int64 => "long", TypeCode.UInt64 => "ulong", TypeCode.Single => "float", TypeCode.Double => "double",
            TypeCode.Decimal => "decimal", TypeCode.String => "string",
            _ => t == typeof(object) ? "object" : t == typeof(void) ? "void" : null,
        };
        if (keyword is not null) return keyword + mark;
        if (t.IsGenericType)
        {
            Type[] args = t.GetGenericArguments();
            NullabilityInfo[] argInfo = info?.GenericTypeArguments ?? [];
            string Arg(int i) => Friendly(args[i], i < argInfo.Length ? argInfo[i] : null, names);
            if (t.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true)
            {
                string?[] own = [.. args.Select(_ => names?.Dequeue())];
                return "(" + string.Join(", ", args.Select((_, i) => own[i] is { } n ? $"{Arg(i)} {n}" : Arg(i))) + ")" + mark;
            }
            string name = t.Name[..t.Name.IndexOf('`')];
            return name + "<" + string.Join(", ", args.Select((_, i) => Arg(i))) + ">" + mark;
        }
        return (t.DeclaringType is { } outer && !t.IsGenericParameter ? TypeName(outer) + "." : "") + t.Name + mark;
    }

    // ---- documentation IDs, as the compiler writes them (ECMA-334, annex D) ----

    private static string DocId(Type t) => (t.FullName ?? t.Name).Replace('+', '.');

    private static string MethodId(MethodInfo m)
    {
        string id = "M:" + DocId(m.DeclaringType!) + "." + m.Name + (m.IsGenericMethodDefinition ? "``" + m.GetGenericArguments().Length : "") + ParameterIds(m);
        return m.Name is "op_Implicit" or "op_Explicit" ? id + "~" + TypeId(m.ReturnType) : id;
    }

    private static string ParameterIds(MethodBase m) => ParameterIds(m.GetParameters());

    private static string ParameterIds(ParameterInfo[] ps) => ps.Length == 0 ? "" : "(" + string.Join(",", ps.Select(p => TypeId(p.ParameterType))) + ")";

    private static string TypeId(Type t)
    {
        if (t.IsByRef) return TypeId(t.GetElementType()!) + "@";
        if (t.IsArray) return TypeId(t.GetElementType()!) + "[]";
        if (t.IsGenericParameter) return (t.DeclaringMethod is null ? "`" : "``") + t.GenericParameterPosition;
        if (t.IsGenericType)
        {
            string name = t.GetGenericTypeDefinition().FullName!;
            name = name[..name.IndexOf('`')].Replace('+', '.');
            return name + "{" + string.Join(",", t.GetGenericArguments().Select(TypeId)) + "}";
        }
        return t.FullName!.Replace('+', '.');
    }

    private static string Operator(string name) => name switch
    {
        "op_Equality" => "==", "op_Inequality" => "!=", "op_Implicit" => "implicit", "op_Explicit" => "explicit",
        "op_Addition" => "+", "op_Subtraction" => "-", "op_Multiply" => "*", "op_Division" => "/",
        "op_LessThan" => "<", "op_GreaterThan" => ">", "op_LessThanOrEqual" => "<=", "op_GreaterThanOrEqual" => ">=",
        _ => name,
    };
}
