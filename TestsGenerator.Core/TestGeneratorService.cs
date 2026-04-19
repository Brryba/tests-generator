using System.Threading.Tasks.Dataflow;
using TestsGenerator.Core.Roslyn;

namespace TestsGenerator.Core
{
    public class TestGeneratorService
    {
        private readonly int _maxReadTasks;
        private readonly int _maxProcessTasks;
        private readonly int _maxWriteTasks;

        public TestGeneratorService(int maxReadTasks, int maxProcessTasks, int maxWriteTasks)
        {
            _maxReadTasks = maxReadTasks;
            _maxProcessTasks = maxProcessTasks;
            _maxWriteTasks = maxWriteTasks;
        }

        public async Task GenerateAsync(IEnumerable<string> sourceFiles, string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);

            var readBlock = new TransformBlock<string, string>(async filePath =>
            {
                using var reader = new StreamReader(filePath);
                return await reader.ReadToEndAsync();
            }, 
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = _maxReadTasks });

            var generateBlock = new TransformManyBlock<string, GeneratedFile>(sourceCode =>
            {
                var analyzer = new SyntaxAnalyzer();
                var generator = new TestClassGenerator();
                var classInfos = analyzer.Analyze(sourceCode);

                var generatedFiles = new List<GeneratedFile>(classInfos.Count);

                foreach (var classInfo in classInfos)
                {
                    var testCode = generator.Generate(classInfo);
                    generatedFiles.Add(new GeneratedFile
                    {
                        FileName = $"{classInfo.Name}Tests.cs",
                        SourceCode = testCode
                    });
                }

                return generatedFiles;
            }, 
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = _maxProcessTasks });

            var writeBlock = new ActionBlock<GeneratedFile>(async file =>
            {
                var filePath = Path.Combine(outputDirectory, file.FileName);
                using var writer = new StreamWriter(filePath);
                await writer.WriteAsync(file.SourceCode);
            }, 
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = _maxWriteTasks });

            var linkOptions = new DataflowLinkOptions { PropagateCompletion = true };
            
            readBlock.LinkTo(generateBlock, linkOptions);
            generateBlock.LinkTo(writeBlock, linkOptions);

            foreach (var file in sourceFiles)
            {
                await readBlock.SendAsync(file);
            }

            readBlock.Complete();

            await Task.WhenAll(readBlock.Completion, generateBlock.Completion, writeBlock.Completion);
        }

        private class GeneratedFile
        {
            public string FileName { get; init; }
            public string SourceCode { get; init; }
        }
    }
}