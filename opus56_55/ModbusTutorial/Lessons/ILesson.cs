namespace ModbusTutorial.Lessons;

public interface ILesson
{
    int Number { get; }

    string Title { get; }

    Task RunAsync(CancellationToken cancellationToken);
}
