namespace lab1;

public interface ISkipStrategy
{
    string Name { get; }
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}