using System.ComponentModel.DataAnnotations;

namespace CompanyManagementAPI.DTOs;

public record DepartmentRequest(
    [Required, StringLength(100)] string Name,
    [StringLength(500)] string? Description,
    [StringLength(200)] string? Location
);

public record EmployeeRequest(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Salary,
    [Required] DateTime? HireDate,
    [Range(1, int.MaxValue)] int DepartmentId
);

public record DepartmentInfo(
    int Id,
    string Name,
    string Description,
    string Location,
    DateTime CreatedAt
);

public record EmployeeSummary(
    int Id,
    string FullName,
    string Email,
    decimal Salary,
    DateTime HireDate,
    int DepartmentId
);

public record DepartmentResponse(
    int Id,
    string Name,
    string Description,
    string Location,
    DateTime CreatedAt,
    IReadOnlyList<EmployeeSummary> Employees
);

public record EmployeeResponse(
    int Id,
    string FullName,
    string Email,
    decimal Salary,
    DateTime HireDate,
    int DepartmentId,
    DepartmentInfo Department
);
