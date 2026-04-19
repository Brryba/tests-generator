namespace TestsGenerator.Core.Models
{
    public class ClassInfo
    {
        public string Name { get; init; }
        public string Namespace { get; init; }

        public IReadOnlyList<MethodInfo> Methods { get; init; }

        public IReadOnlyList<ParameterInfo> ConstructorDependencies { get; init; }
    }
}