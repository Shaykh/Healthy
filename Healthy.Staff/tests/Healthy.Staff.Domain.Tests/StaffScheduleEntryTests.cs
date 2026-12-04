using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Shouldly;

namespace Healthy.Staff.Domain.Tests;

public class StaffScheduleEntryTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var result = StaffScheduleEntry.Create(1, new TimeOnly(9, 0), new TimeOnly(17, 0));

        result.IsSuccess.ShouldBeTrue();
        result.Value.DayOfWeek.ShouldBe(1);
        result.Value.StartTime.ShouldBe(new TimeOnly(9, 0));
        result.Value.EndTime.ShouldBe(new TimeOnly(17, 0));
    }

    [Fact]
    public void Create_WithInvalidDayOfWeek_ReturnsFailure()
    {
        var result = StaffScheduleEntry.Create(7, new TimeOnly(9, 0), new TimeOnly(17, 0));

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("DayOfWeek");
    }

    [Fact]
    public void Create_WithNegativeDayOfWeek_ReturnsFailure()
    {
        var result = StaffScheduleEntry.Create(-1, new TimeOnly(9, 0), new TimeOnly(17, 0));

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEndTimeBeforeOrEqualStartTime_ReturnsFailure()
    {
        var result = StaffScheduleEntry.Create(1, new TimeOnly(17, 0), new TimeOnly(9, 0));

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("EndTime");
    }

    [Fact]
    public void Create_WithEndTimeEqualStartTime_ReturnsFailure()
    {
        var result = StaffScheduleEntry.Create(1, new TimeOnly(9, 0), new TimeOnly(9, 0));

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }
}
