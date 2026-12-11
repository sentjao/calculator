using System.Reflection;
using Microsoft.Extensions.Logging;

namespace Calculator.Gui.Tests;

/// <summary>
/// A logger kept in a static field is created when its class is first used. For
/// <c>App</c> that's before <c>OnStartup</c> sets the logger factory, so it would log nothing,
/// forever. Classes fetch their logger when they log, through a property (<c>=&gt;</c>, not
/// <c>=</c>), so no static field may hold one.
/// </summary>
public class LoggerFieldTests
{
    [Fact]
    public void No_class_in_the_gui_keeps_a_logger_in_a_static_field()
    {
        var fields = typeof(App).Assembly.GetTypes()
            .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(field => typeof(ILogger).IsAssignableFrom(field.FieldType))
            .Select(field => $"{field.DeclaringType}.{field.Name}");

        Assert.Empty(fields);
    }
}
