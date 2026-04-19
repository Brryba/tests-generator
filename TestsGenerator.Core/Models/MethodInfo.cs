namespace TestsGenerator.Core.Models
{
    public class MethodInfo
    {
        public string Name { get; init; }
        public string ReturnType { get; init; }

        public IReadOnlyList<ParameterInfo> Parameters { get; init; }
    }
}