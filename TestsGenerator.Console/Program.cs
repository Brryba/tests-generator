using TestsGenerator.Core;

namespace TestsGenerator.Console
{
    public static class Program
    {
        public static async Task Main(string[] args)
        {
            var outputDirectory = args[0];
            
            int.TryParse(args[1], out var maxRead);
            int.TryParse(args[2], out var maxProcess);
            int.TryParse(args[3], out var maxWrite);

            var maxReadTasks = Math.Max(1, maxRead);
            var maxProcessTasks = Math.Max(1, maxProcess);
            var maxWriteTasks = Math.Max(1, maxWrite);

            var sourceFiles = args.Skip(4).Where(File.Exists).ToList();

            if (!sourceFiles.Any())
            {
                System.Console.WriteLine("No valid source files found or provided.");
                return;
            }

            var service = new TestGeneratorService(maxReadTasks, maxProcessTasks, maxWriteTasks);

            System.Console.WriteLine($"Starting generation for {sourceFiles.Count} file(s)...");
            System.Console.WriteLine($"Pipeline constraints: Read={maxReadTasks}, Process={maxProcessTasks}, Write={maxWriteTasks}");
            
            await service.GenerateAsync(sourceFiles, outputDirectory);

            System.Console.WriteLine($"Generation completed successfully. Check '{outputDirectory}' folder.");
        }
    }
}