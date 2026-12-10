using System;
using MaterialWasm;
using Xunit;

namespace MaterialTests;

public class NumberTests
{
    [Theory]
    [InlineData("0", 0)]
    [InlineData("12", 12)]
    [InlineData("+7", 7)]
    [InlineData("-3.5", -3.5)]
    [InlineData("0.25", 0.25)]
    public void ReadsWholeAndDecimalNumbers(string text, double expected)
    {
        Assert.True(Numbers.TryNumber(text, out var value));
        Assert.Equal(expected, value, 3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("1 2")]
    [InlineData("-")]
    [InlineData("+")]
    public void RefusesTextThatIsNotANumber(string text)
    {
        Assert.False(Numbers.TryNumber(text, out _));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(12, "12")]
    [InlineData(-2.25, "-2.25")]
    [InlineData(3.5, "3.5")]
    [InlineData(12.3456, "12.346")]
    [InlineData(1.0004, "1")]
    public void WritesANumberBackForTheField(double value, string expected)
    {
        Assert.Equal(expected, Numbers.Format(value));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(7, "7")]
    [InlineData(12345, "12345")]
    public void WritesDigits(long value, string expected)
    {
        Assert.Equal(expected, Numbers.Digits(value));
    }
}

public class EmailTests
{
    [Theory]
    [InlineData("a@b.co")]
    [InlineData("first.last@example.org")]
    [InlineData("x@y.io")]
    public void AcceptsAnAddress(string text)
    {
        Assert.True(TextRules.IsEmail(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab.co")]
    [InlineData("@b.co")]
    [InlineData("a@")]
    [InlineData("a b@c.co")]
    [InlineData("a@b.")]
    [InlineData("a@.co")]
    public void RefusesWhatIsNotAnAddress(string text)
    {
        Assert.False(TextRules.IsEmail(text));
    }
}

public class PagingTests
{
    [Theory]
    [InlineData(12, 5, 3)]
    [InlineData(0, 5, 1)]
    [InlineData(5, 5, 1)]
    [InlineData(6, 5, 2)]
    [InlineData(12, 0, 1)]
    public void CountsThePages(int total, int pageSize, int expected)
    {
        Assert.Equal(expected, Paging.PageCount(total, pageSize));
    }

    [Theory]
    [InlineData(1, 5, 0)]
    [InlineData(3, 5, 10)]
    [InlineData(2, 0, 0)]
    public void StartsAtTheFirstRowOfAPage(int page, int pageSize, int expected)
    {
        Assert.Equal(expected, Paging.Start(page, pageSize));
    }

    [Theory]
    [InlineData(0, 5, 12, 5)]
    [InlineData(10, 5, 12, 12)]
    [InlineData(0, 5, 3, 3)]
    [InlineData(0, 0, 12, 12)]
    public void EndsAfterTheLastRowOfAPage(int start, int pageSize, int total, int expected)
    {
        Assert.Equal(expected, Paging.End(start, pageSize, total));
    }
}

public class CalendarTests
{
    [Theory]
    [InlineData(2024, 1, 1, 0)]   // Monday
    [InlineData(2026, 12, 1, 1)]  // Tuesday
    [InlineData(2026, 10, 1, 3)]  // Thursday
    [InlineData(2026, 11, 1, 6)]  // Sunday
    public void PutsTheFirstOfTheMonthInTheMondayColumn(int year, int month, int day, int expected)
    {
        Assert.Equal(expected, CalendarMath.MondayOffset(new DateTime(year, month, day)));
    }
}
