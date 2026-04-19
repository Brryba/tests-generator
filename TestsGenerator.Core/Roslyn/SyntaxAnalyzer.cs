using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestsGenerator.Core.Models;

namespace TestsGenerator.Core.Roslyn
{
    public class SyntaxAnalyzer
    {
        public IReadOnlyList<ClassInfo> Analyze(string sourceCode)
        {
            var tree = CSharpSyntaxTree.ParseText(sourceCode);
            var root = tree.GetCompilationUnitRoot();

            var namespaceName = GetNamespace(root);

            var classes = root.DescendantNodes()
                .OfType<ClassDeclarationSyntax>()
                .Select(c => AnalyzeClass(c, namespaceName))
                .ToList();

            return classes;
        }

        private static string GetNamespace(CompilationUnitSyntax root)
        {
            var ns = root.DescendantNodes()
                .OfType<NamespaceDeclarationSyntax>()
                .FirstOrDefault();

            return ns?.Name.ToString() ?? string.Empty;
        }

        private ClassInfo AnalyzeClass(ClassDeclarationSyntax classNode, string namespaceName)
        {
            var methods = classNode.Members
                .OfType<MethodDeclarationSyntax>()
                .Where(m => IsPublic(m))
                .Select(AnalyzeMethod)
                .ToList();

            var constructor = classNode.Members
                .OfType<ConstructorDeclarationSyntax>()
                .FirstOrDefault();

            var constructorDependencies = constructor == null
                ? new List<ParameterInfo>()
                : constructor.ParameterList.Parameters
                    .Select(AnalyzeParameter)
                    .ToList();

            return new ClassInfo
            {   
                Name = classNode.Identifier.Text,
                Namespace = namespaceName,
                Methods = methods,
                ConstructorDependencies = constructorDependencies
            };
        }

        private MethodInfo AnalyzeMethod(MethodDeclarationSyntax method)
        {
            var parameters = method.ParameterList.Parameters
                .Select(AnalyzeParameter)
                .ToList();

            return new MethodInfo
            {
                Name = method.Identifier.Text,
                ReturnType = method.ReturnType.ToString(),
                Parameters = parameters
            };
        }

        private ParameterInfo AnalyzeParameter(ParameterSyntax parameter)
        {
            var typeName = parameter.Type?.ToString() ?? string.Empty;

            return new ParameterInfo
            {
                Name = parameter.Identifier.Text,
                Type = typeName,
                IsInterface = typeName.StartsWith("I")
            };
        }

        private static bool IsPublic(MethodDeclarationSyntax method)
        {
            return method.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword));
        }
    }
}