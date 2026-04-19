using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestsGenerator.Core.Models;

namespace TestsGenerator.Core.Roslyn
{
    public class TestClassGenerator
    {
        public string Generate(ClassInfo classInfo)
        {
            var hasMocks = classInfo.ConstructorDependencies.Any(d => d.IsInterface);

            var compilationUnit = SyntaxFactory.CompilationUnit()
                .AddUsings(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("NUnit.Framework")));

            if (hasMocks)
            {
                compilationUnit = compilationUnit.AddUsings(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("Moq")));
            }

            var namespaceName = string.IsNullOrEmpty(classInfo.Namespace) ? "Tests" : $"{classInfo.Namespace}.Tests";
            var namespaceDeclaration = SyntaxFactory.NamespaceDeclaration(SyntaxFactory.ParseName(namespaceName));

            var classDeclaration = CreateTestClass(classInfo);

            namespaceDeclaration = namespaceDeclaration.AddMembers(classDeclaration);
            compilationUnit = compilationUnit.AddMembers(namespaceDeclaration);

            return compilationUnit.NormalizeWhitespace().ToFullString();
        }

        private ClassDeclarationSyntax CreateTestClass(ClassInfo classInfo)
        {
            var classDeclaration = SyntaxFactory.ClassDeclaration($"{classInfo.Name}Tests")
                .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
                .AddAttributeLists(
                    SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.Attribute(SyntaxFactory.ParseName("TestFixture")))));

            var members = new List<MemberDeclarationSyntax>();

            members.Add(SyntaxFactory.FieldDeclaration(
                SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName(classInfo.Name))
                    .AddVariables(SyntaxFactory.VariableDeclarator("_myClassUnderTest")))
                .AddModifiers(SyntaxFactory.Token(SyntaxKind.PrivateKeyword)));

            foreach (var dep in classInfo.ConstructorDependencies.Where(d => d.IsInterface))
            {
                members.Add(SyntaxFactory.FieldDeclaration(
                    SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName($"Mock<{dep.Type}>"))
                        .AddVariables(SyntaxFactory.VariableDeclarator($"_{dep.Name.ToLower()}Mock")))
                    .AddModifiers(SyntaxFactory.Token(SyntaxKind.PrivateKeyword)));
            }

            members.Add(CreateSetUpMethod(classInfo));
            members.AddRange(GenerateTestMethods(classInfo));

            return classDeclaration.AddMembers(members.ToArray());
        }

        private MethodDeclarationSyntax CreateSetUpMethod(ClassInfo classInfo)
        {
            var statements = new List<StatementSyntax>();
            var constructorArgs = new List<ArgumentSyntax>();

            foreach (var dep in classInfo.ConstructorDependencies)
            {
                if (dep.IsInterface)
                {
                    var mockName = $"_{dep.Name.ToLower()}Mock";
                    
                    statements.Add(SyntaxFactory.ExpressionStatement(
                        SyntaxFactory.AssignmentExpression(
                            SyntaxKind.SimpleAssignmentExpression,
                            SyntaxFactory.IdentifierName(mockName),
                            SyntaxFactory.ObjectCreationExpression(SyntaxFactory.ParseTypeName($"Mock<{dep.Type}>"))
                                .WithArgumentList(SyntaxFactory.ArgumentList())
                        )));

                    constructorArgs.Add(SyntaxFactory.Argument(
                        SyntaxFactory.MemberAccessExpression(
                            SyntaxKind.SimpleMemberAccessExpression,
                            SyntaxFactory.IdentifierName(mockName),
                            SyntaxFactory.IdentifierName("Object")
                        )));
                }
                else
                {
                    constructorArgs.Add(SyntaxFactory.Argument(
                        SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(dep.Type))));
                }
            }

            statements.Add(SyntaxFactory.ExpressionStatement(
                SyntaxFactory.AssignmentExpression(
                    SyntaxKind.SimpleAssignmentExpression,
                    SyntaxFactory.IdentifierName("_myClassUnderTest"),
                    SyntaxFactory.ObjectCreationExpression(SyntaxFactory.ParseTypeName(classInfo.Name))
                        .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(constructorArgs)))
                )));

            return SyntaxFactory.MethodDeclaration(SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)), "SetUp")
                .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
                .AddAttributeLists(SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Attribute(SyntaxFactory.ParseName("SetUp")))))
                .WithBody(SyntaxFactory.Block(statements));
        }

        private IEnumerable<MethodDeclarationSyntax> GenerateTestMethods(ClassInfo classInfo)
        {
            var grouped = classInfo.Methods.GroupBy(m => m.Name);

            foreach (var group in grouped)
            {
                int index = 1;
                foreach (var method in group)
                {
                    var methodName = group.Count() == 1 ? $"{method.Name}Test" : $"{method.Name}{index++}Test";
                    yield return CreateTestMethod(methodName, method);
                }
            }
        }

        private MethodDeclarationSyntax CreateTestMethod(string testName, MethodInfo method)
        {
            var statements = new List<StatementSyntax>();
            var arguments = new List<ArgumentSyntax>();

            foreach (var p in method.Parameters)
            {
                statements.Add(SyntaxFactory.LocalDeclarationStatement(
                    SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName(p.Type))
                        .AddVariables(SyntaxFactory.VariableDeclarator(p.Name)
                            .WithInitializer(SyntaxFactory.EqualsValueClause(
                                SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(p.Type)))))));

                arguments.Add(SyntaxFactory.Argument(SyntaxFactory.IdentifierName(p.Name)));
            }

            var methodCall = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    SyntaxFactory.IdentifierName("_myClassUnderTest"),
                    SyntaxFactory.IdentifierName(method.Name)))
                .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(arguments)));

            if (method.ReturnType == "void")
            {
                statements.Add(SyntaxFactory.ExpressionStatement(methodCall));
            }
            else
            {
                statements.Add(SyntaxFactory.LocalDeclarationStatement(
                    SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName("var"))
                        .AddVariables(SyntaxFactory.VariableDeclarator("actual")
                            .WithInitializer(SyntaxFactory.EqualsValueClause(methodCall)))));
            }

            if (method.ReturnType != "void")
            {
                statements.Add(SyntaxFactory.LocalDeclarationStatement(
                    SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName(method.ReturnType))
                        .AddVariables(SyntaxFactory.VariableDeclarator("expected")
                            .WithInitializer(SyntaxFactory.EqualsValueClause(
                                SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(method.ReturnType)))))));

                statements.Add(SyntaxFactory.ExpressionStatement(
                    SyntaxFactory.InvocationExpression(
                        SyntaxFactory.MemberAccessExpression(
                            SyntaxKind.SimpleMemberAccessExpression,
                            SyntaxFactory.IdentifierName("Assert"),
                            SyntaxFactory.IdentifierName("That")))
                    .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(new[]
                    {
                        SyntaxFactory.Argument(SyntaxFactory.IdentifierName("actual")),
                        SyntaxFactory.Argument(
                            SyntaxFactory.InvocationExpression(
                                SyntaxFactory.MemberAccessExpression(
                                    SyntaxKind.SimpleMemberAccessExpression,
                                    SyntaxFactory.IdentifierName("Is"),
                                    SyntaxFactory.IdentifierName("EqualTo")))
                            .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(
                                SyntaxFactory.Argument(SyntaxFactory.IdentifierName("expected"))))))
                    })))));
            }

            statements.Add(SyntaxFactory.ExpressionStatement(
                SyntaxFactory.InvocationExpression(
                    SyntaxFactory.MemberAccessExpression(
                        SyntaxKind.SimpleMemberAccessExpression,
                        SyntaxFactory.IdentifierName("Assert"),
                        SyntaxFactory.IdentifierName("Fail")))
                .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Argument(SyntaxFactory.LiteralExpression(
                        SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal("autogenerated"))))))));

            return SyntaxFactory.MethodDeclaration(SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)), testName)
                .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
                .AddAttributeLists(SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Attribute(SyntaxFactory.ParseName("Test")))))
                .WithBody(SyntaxFactory.Block(statements));
        }
    }
}