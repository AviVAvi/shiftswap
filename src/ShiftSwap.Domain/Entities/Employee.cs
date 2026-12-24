namespace ShiftSwap.Domain.Entities;

public enum EmployeeRole { Employee, Manager }

public class Employee
{
    private Employee() { }

    public Employee(Guid userId, int teamId, string name, EmployeeRole role, int annualLeaveDays)
    {
        UserId = userId;
        TeamId = teamId;
        Name = name;
        Role = role;
        AnnualLeaveDays = annualLeaveDays;
    }

    public int Id { get; private set; }
    public Guid UserId { get; private set; }
    public int TeamId { get; private set; }
    public string Name { get; private set; } = "";
    public EmployeeRole Role { get; private set; }
    public int AnnualLeaveDays { get; private set; }

    public bool IsManager => Role == EmployeeRole.Manager;
}
