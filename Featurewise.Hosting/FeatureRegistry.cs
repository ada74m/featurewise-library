using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Featurewise;

// What Features needs to know about registered features beyond the container: the service they belong
// to, and their names and result types, which JSON serialization uses. One registry is shared by a
// service collection's builders and its Features.
internal sealed class FeatureRegistry(string service)
{
    private readonly Dictionary<Type, string> _featureNamesByArgsType = new();
    private readonly Dictionary<Type, FeatureFamily> _familiesByArgsType = new();

    public string Service { get; } = service;

    // The registered features' result types, and every type that one of them holds.
    private readonly HashSet<Type> _resultTypes = new();

    // Adding a feature again under the same name does nothing, so a feature's links can be registered
    // before or after the feature itself.
    public void Add(Type argsType, string name, Type resultType)
    {
        if (_featureNamesByArgsType.GetValueOrDefault(argsType) == name)
            return;

        if (_featureNamesByArgsType.ContainsValue(name))
            throw new InvalidOperationException($"another registered feature is already named {name}");

        _featureNamesByArgsType.Add(argsType, name);
        _familiesByArgsType.Add(argsType, Features.FamilyOfFeatureType(Features.GenericArgumentsOf(argsType, typeof(Link<,>))![0]));
        AddResultType(resultType);
    }

    // The name and family of the feature a link type invokes, if it's registered.
    public bool TryGet(Type linkType, out string name, out FeatureFamily family)
    {
        family = default;
        return _featureNamesByArgsType.TryGetValue(linkType, out name!) && _familiesByArgsType.TryGetValue(linkType, out family);
    }

    // The arguments type of the feature, or the links, registered under a name unqualified by the service,
    // or null if nothing is.
    public Type? ArgsTypeNamed(string name) =>
        _featureNamesByArgsType.FirstOrDefault(entry => entry.Value == name).Key;

    public JsonSerializerOptions ConfigureJson(JsonSerializerOptions options)
    {
        options.Converters.Add(new LinkJsonConverterFactory(this));
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(RequireLinkArguments)
            .WithAddedModifier(AddCaseNames);

        // Clients and other serializers needn't put the feature or case name first.
        options.AllowOutOfOrderMetadataProperties = true;
        return options;
    }

    // Links come back from clients, so a link's JSON must supply every non-nullable argument that has
    // no default, and mustn't make any of them null. This is .NET's RespectRequiredConstructorParameters
    // and RespectNullableAnnotations, applied to links alone so that a host's other types are read as
    // they always were, and leaving nullable arguments optional.
    private static void RequireLinkArguments(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object || !typeof(Link).IsAssignableFrom(typeInfo.Type))
            return;

        var nullability = new NullabilityInfoContext();
        var nonNullableReferences = new List<PropertyInfo>();
        foreach (var property in typeInfo.Properties)
        {
            if (property.AttributeProvider is not PropertyInfo member || !IsNonNullable(member, nullability))
                continue;

            if (property.AssociatedParameter is { HasDefaultValue: false })
                property.IsRequired = true;
            if (!member.PropertyType.IsValueType)
                nonNullableReferences.Add(member);
        }

        if (nonNullableReferences.Count == 0)
            return;

        // The serializer doesn't check nullability of constructor arguments unless told to for every
        // type, so check after deserializing, keeping whatever already runs then, such as Link's own.
        var onDeserialized = typeInfo.OnDeserialized;
        typeInfo.OnDeserialized = link =>
        {
            onDeserialized?.Invoke(link);
            foreach (var member in nonNullableReferences)
                if (member.GetValue(link) is null)
                    throw new JsonException($"{typeInfo.Type.Name}.{member.Name} can't be null");
        };
    }

    private static bool IsNonNullable(PropertyInfo member, NullabilityInfoContext nullability) =>
        member.PropertyType.IsValueType
            ? Nullable.GetUnderlyingType(member.PropertyType) is null
            : nullability.Create(member).WriteState == NullabilityState.NotNull;

    // Adds a result type and, through its cases and public properties, whatever it holds, so that a type
    // with cases keeps its case names inside a result as a result itself does. A link's arguments aren't
    // part of the result. Nor are the properties of .NET's own types, though a collection's elements are.
    private void AddResultType(Type type)
    {
        if (typeof(Link).IsAssignableFrom(type))
            return;

        if (type.GetElementType() is { } element)
        {
            AddResultType(element);
            return;
        }

        foreach (var argument in type.GetGenericArguments())
            AddResultType(argument);

        if (type.Namespace is "System" || type.Namespace?.StartsWith("System.", StringComparison.Ordinal) is true || !_resultTypes.Add(type))
            return;

        // A type that is a collection, such as a class derived from List<T>, holds its elements.
        foreach (var collection in type.GetInterfaces().Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)))
            AddResultType(collection);
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            AddResultType(property.PropertyType);
        foreach (var @case in CasesOf(type))
            AddResultType(@case);
    }

    // Makes a result type, or a type that a result holds, polymorphic over its cases, if it has any, using
    // case names as type discriminators. A case counts as one of its own derived types, so it carries its
    // case name however it's declared, unless it's sealed: sealed types can't be polymorphic, so a
    // sealed case names itself only when written through its result type.
    private void AddCaseNames(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object || typeInfo.Type.IsSealed)
            return;

        // A case goes by the type it's a case of, even though it's also a type that a result holds.
        var resultType = typeInfo.Type.DeclaringType is { } declaringType && _resultTypes.Contains(declaringType) && declaringType.IsAssignableFrom(typeInfo.Type) ? declaringType
            : _resultTypes.Contains(typeInfo.Type) ? typeInfo.Type
            : null;
        if (resultType is null)
            return;

        var cases = CasesOf(resultType).Where(typeInfo.Type.IsAssignableFrom).ToList();
        if (cases.Count == 0)
            return;

        typeInfo.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = Features.CaseProperty };
        foreach (var @case in cases)
            typeInfo.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(@case, @case.Name));
    }

    // The cases of a type with cases: concrete public types nested in an abstract type and derived from
    // it. Empty for any other type, and for one whose own attributes say how its derived types are written.
    private static IEnumerable<Type> CasesOf(Type resultType) =>
        resultType.IsAbstract && !resultType.IsDefined(typeof(JsonPolymorphicAttribute), false) && !resultType.IsDefined(typeof(JsonDerivedTypeAttribute), false)
            ? resultType.GetNestedTypes().Where(nested => !nested.IsAbstract && resultType.IsAssignableFrom(nested))
            : [];
}
