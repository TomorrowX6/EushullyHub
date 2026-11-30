namespace Ome.Engine.Moc;

/// <summary>
/// A model's parameters as its context holds them (native's <c>ModelContext</c>: ids <c>+0x10</c>, values <c>+0x14</c>,
/// minimums <c>+0x1c</c>, maximums <c>+0x20</c>). Its init (<c>0x4c5050</c>) adds each of the model's parameters with its
/// default as its value. A motion that names a parameter the model lacks adds one
/// (<c>ModelContext::getParamIndex@0x4c4fd0</c>, <c>addParam@0x4c4e90</c>: value 0, range ±1,000,000), which the model
/// never reads.
/// </summary>
public sealed class MocParameters
{
    private const float DummyRange = 1_000_000f;

    private readonly List<string> _ids = new();
    private readonly List<float> _values = new(), _minimums = new(), _maximums = new();
    // getParamIndex searches from the last parameter down, so a repeated id finds its last.
    private readonly Dictionary<string, int> _last = new(StringComparer.Ordinal);

    public MocParameters(IEnumerable<MocParameter> parameters)
    {
        foreach (MocParameter parameter in parameters)
            Add(parameter.Id, parameter.Default, parameter.Minimum, parameter.Maximum);
    }

    public int Count => _values.Count;

    public string Id(int index) => _ids[index];
    public float Minimum(int index) => _minimums[index];
    public float Maximum(int index) => _maximums[index];

    /// <summary>A parameter's value.</summary>
    public float this[int index] => _values[index];

    /// <summary><c>getParamIndex@0x4c4fd0</c>: the parameter of that id, added when the model has none.</summary>
    public int IndexOf(string id)
        => _last.TryGetValue(id, out int index) ? index : Add(id, 0f, -DummyRange, DummyRange);

    /// <summary>The parameter's index, or -1 when there is none; nothing is added.</summary>
    public int Find(string id) => _last.TryGetValue(id, out int index) ? index : -1;

    /// <summary><c>ModelContext::setParamFloat@0x4c43d0</c>: NaN is 0, the value is clamped to the parameter's range, and
    /// an index past the last does nothing.</summary>
    public void Set(int index, float value)
    {
        if (float.IsNaN(value)) value = 0f;
        if ((uint)index >= (uint)_values.Count) return;
        if (value < _minimums[index]) value = _minimums[index];
        if (_maximums[index] < value) value = _maximums[index];
        _values[index] = value;
    }

    private int Add(string id, float value, float minimum, float maximum)
    {
        int index = _values.Count;
        _ids.Add(id);
        _values.Add(value);
        _minimums.Add(minimum);
        _maximums.Add(maximum);
        _last[id] = index;
        return index;
    }
}
