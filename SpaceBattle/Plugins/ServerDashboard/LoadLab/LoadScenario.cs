namespace SpaceBattle.Dashboard;

internal sealed record LoadScenario(string Workload = "messages", string Profile = "steady", string Queue = "priority",
    int DurationSeconds = 12, int Rate = 600, int Workers = 2, int Capacity = 128, int WorkMicroseconds = 0,
    double WaitBudgetMs = 20, double RejectionBudgetPct = 1)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        void Check(string field, bool valid, string message)
        {
            if (!valid) errors[field] = [message];
        }

        void Range(string field, double value, double minimum, double maximum, string message) =>
            Check(field, value >= minimum && value <= maximum, message);

        Check(nameof(Workload), LoadWorkloads.Contains(Workload), "Неизвестный сценарий.");
        Check(nameof(Profile), LoadProfiles.Contains(Profile), "Неизвестный профиль.");
        Check(nameof(Queue), Queue is "fifo" or "priority", "Неизвестный тип очереди.");
        Range(nameof(DurationSeconds), DurationSeconds, 2, 45, "От 2 до 45 секунд.");
        Range(nameof(Rate), Rate, 20, 2000, "От 20 до 2000 операций в секунду.");
        Range(nameof(Workers), Workers, 1, 4, "От 1 до 4 потоков.");
        Range(nameof(Capacity), Capacity, 4, 512, "От 4 до 512 операций на поток.");
        Range(nameof(WorkMicroseconds), WorkMicroseconds, 0, 1500, "От 0 до 1500 мкс.");
        Range(nameof(WaitBudgetMs), WaitBudgetMs, .1, 5000, "От 0,1 до 5000 мс.");
        Range(nameof(RejectionBudgetPct), RejectionBudgetPct, 0, 100, "От 0 до 100 процентов.");
        return errors;
    }

    public int Target(double seconds)
    {
        var time = Math.Clamp(seconds, 0, DurationSeconds);
        var demand = LoadProfiles.At(Profile, time, DurationSeconds);
        return (int)Math.Floor(Rate * demand);
    }
}
