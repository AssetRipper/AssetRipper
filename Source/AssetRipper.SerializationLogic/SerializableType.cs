namespace AssetRipper.SerializationLogic;

public abstract class SerializableType
{
	public readonly record struct Field(SerializableType Type, int ArrayDepth, string Name, bool Align)
	{
		public override string? ToString()
		{
			if (Type == null)
			{
				return base.ToString();
			}

			return $"{Type}{string.Concat(Enumerable.Repeat("[]", ArrayDepth))} {Name}";
		}

		public bool IsArray => ArrayDepth == 1;
	}

	protected SerializableType(string? @namespace, PrimitiveType type, string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		Namespace = @namespace;
		Type = type;
		Name = name;
	}

	public bool IsPrimitive()
	{
		return Type.IsCSharpPrimitive();
	}

	public bool IsEngineStruct()
	{
		return MonoUtils.IsEngineStruct(Namespace, Name);
	}

	public bool IsEnginePointer()
	{
		return MonoUtils.IsObject(Namespace, Name) || MonoUtils.IsMonoPrime(Namespace, Name);
	}

	public override string ToString() => FullName;

	public string FullName => string.IsNullOrEmpty(Namespace) ? Name : $"{Namespace}.{Name}";

	public string? Namespace { get; }
	public PrimitiveType Type { get; }
	public string Name { get; }
	public IReadOnlyList<Field> Fields { get; protected set; } = [];

	/// <summary>Adapts an assembly-derived script layout to files which store the registry before the script fields.</summary>
	public SerializableType WithLeadingManagedReferenceRegistry()
	{
		if (Fields.Count < 2 || Fields[^1].Type != ManagedReferenceTypes.Registry)
		{
			return this;
		}
		return new LeadingRegistryType(this);
	}

	private sealed class LeadingRegistryType : SerializableType
	{
		public LeadingRegistryType(SerializableType source) : base(source.Namespace, source.Type, source.Name)
		{
			Fields = [source.Fields[^1], .. source.Fields.SkipLast(1)];
			MaxDepth = source.MaxDepth;
			Version = source.Version;
			FlowMappedInYaml = source.FlowMappedInYaml;
		}

		public override int Version { get; }
		public override bool FlowMappedInYaml { get; }
	}

	public virtual int Version => 1;
	public virtual bool FlowMappedInYaml => false;
	/// <summary>
	/// The maximum depth of the structure.
	/// </summary>
	/// <remarks>
	/// A type with no fields has a depth of 0, such as a primitive type, including strings.<br/>
	/// A type with a single field has a depth of 1 + the depth of that field.<br/>
	/// Arrays do not increase depth. For example, a type with a string[] field has a depth of 1, not 2.<br/>
	/// Despite technically having two numeric fields, PPtrs are treated as primitive types with a depth of 0.<br/>
	/// A negative value means that the depth is not yet known.
	/// </remarks>
	public int MaxDepth { get; protected set; } = -1;
	public bool IsMaxDepthKnown => MaxDepth >= 0;
	private HashSet<SerializableType>? _cyclicReferences;

	internal protected void AddCyclicReference(SerializableType other)
	{
		_cyclicReferences ??= [];
		_cyclicReferences.Add(other);
	}

	internal protected bool IsCyclicReference(SerializableType other)
	{
		return _cyclicReferences is not null && _cyclicReferences.Contains(other);
	}
}
