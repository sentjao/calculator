using System.Reflection;
using Calculator.Core;
using Microsoft.Extensions.Logging;

namespace Calculator.Tests;

/// <summary>
/// A logger kept in a static field is created when its class is first used, which can be
/// before the application sets <see cref="CalculatorLogging.LoggerFactory"/>; it would then
/// log nothing, forever. Classes fetch their logger when they log, through a property
/// (<c>=&gt;</c>, not <c>=</c>), so no static field may hold one.
/// </summary>
public class LoggerFieldTests
{
    [Fact]
    public void No_class_in_the_library_keeps_a_logger_in_a_static_field()
    {
        var fields = typeof(ExpressionEvaluator).Assembly.GetTypes()
            .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(field => typeof(ILogger).IsAssignableFrom(field.FieldType))
            .Select(field => $"{field.DeclaringType}.{field.Name}");

        Assert.Empty(fields);
    }
}
