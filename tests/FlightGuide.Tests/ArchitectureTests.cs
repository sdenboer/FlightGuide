using ArchUnitNET.Domain;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;
using FlightGuide.Core.Domain.Flight;
using FlightGuide.Core.Ports;
using FlightGuide.Core.Services.Conversation;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;
using Architecture = ArchUnitNET.Domain.Architecture;
using Assembly = System.Reflection.Assembly;

namespace FlightGuide.Tests;

/// <summary>
/// The hexagon, enforced: the core depends on nothing, its layers and services depend on each other in one direction,
/// ports speak the core's language, and adapters (one folder, one namespace each) never use each other.
/// Each rule says in its message what is wrong and what to do instead.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly Core = typeof(FlightReading).Assembly;
    private static readonly Assembly Exe = Assembly.Load("FlightGuide");
    private static readonly Assembly ToolsAssembly = Assembly.Load("FlightGuide.ClaudeTools");
    private static readonly Architecture Architecture = new ArchLoader().LoadAssemblies(Core, Exe, ToolsAssembly).Build();

    private const string DomainNamespace = "FlightGuide.Core.Domain";
    private const string PortsNamespace = "FlightGuide.Core.Ports";
    private const string OutboundPortsNamespace = "FlightGuide.Core.Ports.Out";
    private const string ServicesNamespace = "FlightGuide.Core.Services";

    private const string OutsideWorldTypes =
        @"^(System\.IO|System\.Net|System\.Data|Microsoft)\."
        + @"|^System\.Diagnostics\.Process$"
        + @"|^System\.Runtime\.InteropServices\.(Marshal|NativeLibrary)$";

    private const string FileAndDatabaseTypes = @"^System\.IO\.(File|Directory|FileStream|StreamWriter)$|^Microsoft\.Data\.";

    private static readonly string[] SystemClockCalls =
    [
        "DateTime.Now", "DateTime.UtcNow", "DateTimeOffset.Now", "DateTimeOffset.UtcNow", "Thread.Sleep",
    ];

    /// <summary>Which folders of Core\Services each folder may use.</summary>
    private static readonly Dictionary<string, string[]> AllowedServices = new()
    {
        ["App"] = ["Conversation", "Logging"],
        ["Conversation"] = ["Guide", "Logging", "Settings"],
        ["Filters"] = ["Logging"],
        ["Guide"] = ["Filters", "Logging"],
        ["Logging"] = [],
        ["Settings"] = ["Guide"],
    };

    public static TheoryData<string> ServiceFolders => new(FoldersIn(Core, ServicesNamespace));

    public static TheoryData<string> Adapters => new(FoldersIn(Exe, "FlightGuide"));

    [Fact]
    public void Core_references_only_the_base_class_library()
    {
        var others = Core.GetReferencedAssemblies().Select(reference => reference.Name!)
            .Where(name => !name.StartsWith("System.", StringComparison.Ordinal));

        AssertNone(others, "FlightGuide.Core references a library outside the .NET base class library. "
            + "Remove the reference, add an interface in Core\\Ports\\Out, and use the library in an adapter in src\\FlightGuide.");
    }

    [Fact]
    public void Core_does_not_touch_files_network_database_or_the_operating_system()
    {
        Types().That().ResideInAssembly(Core)
            .Should().NotDependOnAny(Types(includeReferenced: true).That().HaveFullNameMatching(OutsideWorldTypes))
            .Because("the core must work without files, network, database or operating system. "
                + "Add an interface in Core\\Ports\\Out for what the core needs, and do the work in an adapter in src\\FlightGuide")
            .Check(Architecture);
    }

    [Fact]
    public void Core_never_reads_the_system_clock()
    {
        var files = Directory.EnumerateFiles(TestFiles.Source("FlightGuide.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.True(files.Count > 0, "This rule found no source files of FlightGuide.Core, so it checks nothing. Correct the folder in this test.");

        var offenders = files.Where(file => SystemClockCalls.Any(call => File.ReadAllText(file).Contains(call)));

        AssertNone(offenders, $"The core reads the system clock or sleeps ({string.Join(", ", SystemClockCalls)}), so a test cannot control the time. "
            + "Use IClock in Core\\Ports\\Out, or take the time as a parameter.");
    }

    [Theory]
    [InlineData(ServicesNamespace)]
    [InlineData(PortsNamespace)]
    public void Domain_uses_no_services_and_no_ports(string otherLayer)
    {
        TypesIn(DomainNamespace).Should().NotDependOnAny(TypesIn(otherLayer))
            .Because("the domain is pure logic and records, and the other layers build on it. "
                + "Move the code that needs a service or a port to Core\\Services, or pass the domain a plain value")
            .Check(Architecture);
    }

    [Fact]
    public void Ports_use_no_services()
    {
        TypesIn(PortsNamespace).Should().NotDependOnAny(TypesIn(ServicesNamespace))
            .Because("services use the ports, never the other way round. "
                + "Move the type that the port needs to Core\\Domain, or define it next to the port in Core\\Ports")
            .Check(Architecture);
    }

    [Theory]
    [MemberData(nameof(ServiceFolders))]
    public void Services_only_use_the_services_they_are_allowed_to(string folder)
    {
        Assert.True(AllowedServices.ContainsKey(folder), $"The folder Core\\Services\\{folder} is not in AllowedServices in ArchitectureTests.cs. "
            + "Add it there with the folders it may use, and make sure that none of those use it back.");

        var forbidden = AllowedServices.Keys.Where(other => other != folder && !AllowedServices[folder].Contains(other));
        foreach (var other in forbidden)
        {
            TypesIn($"{ServicesNamespace}.{folder}").Should().NotDependOnAny(TypesIn($"{ServicesNamespace}.{other}"))
                .Because($"Services\\{folder} may only use: {string.Join(", ", AllowedServices[folder].DefaultIfEmpty("no other folder"))}. "
                    + $"Move the shared code to Core\\Domain or to a folder that both may use, or let {other} call {folder}. "
                    + "Only when the new direction is a deliberate choice and makes no circle, add it to AllowedServices in ArchitectureTests.cs")
                .Check(Architecture);
        }
    }

    [Fact]
    public void Services_do_not_depend_on_each_other_in_circles()
    {
        // Without any folder ArchUnitNET finds no circles, and the rule would pass.
        _ = TypesIn(ServicesNamespace);

        var circles = SliceRuleDefinition.Slices().Matching(ServicesNamespace + ".(*)").Should().BeFreeOfCycles()
            .Evaluate(Architecture).Where(result => !result.Passed).Select(result => result.Description);

        AssertNone(circles, "Folders in Core\\Services use each other in a circle, so none of them can be understood or changed alone. "
            + "Remove one direction: move the shared code to Core\\Domain or to a folder that both may use. Do not allow the circle in AllowedServices.");
    }

    [Fact]
    public void Ports_only_use_types_of_the_core_and_the_base_class_library()
    {
        var ports = Core.GetTypes().Where(IsPort).ToList();
        Assert.True(ports.Count > 0, $"This rule found no interfaces in {PortsNamespace}, so it checks nothing. Correct the namespace in this test.");

        var offenders = new List<string>();
        foreach (var port in ports)
        {
            foreach (var member in port.GetMethods())
            {
                var typesInSignature = member.GetParameters().Select(p => p.ParameterType).Append(member.ReturnType);
                offenders.AddRange(typesInSignature.SelectMany(TypesWithin)
                    .Where(type => !IsCoreOrBaseClassLibrary(type))
                    .Select(type => $"{port.Name}.{member.Name} uses {type.FullName}"));
            }
        }

        AssertNone(offenders, "A port uses a type from outside the core, so the core depends on that library. "
            + "Use a record from Core\\Domain in the port, and convert to it in the adapter.");
    }

    [Theory]
    [MemberData(nameof(Adapters))]
    public void Adapters_never_use_each_other(string adapter)
    {
        var others = FoldersIn(Exe, "FlightGuide").Where(other => other != adapter).SelectMany(other => TypesIn($"FlightGuide.{other}").GetObjects(Architecture));

        TypesIn($"FlightGuide.{adapter}")
            .Should().NotDependOnAny(Types().That().Are(others).As("types of the other adapters"))
            .Because("each adapter must be replaceable without touching another one. "
                + "Let the core call both through ports, or connect them in Program.cs")
            .Check(Architecture);
    }

    [Theory]
    [InlineData("FlightGuide.Web")]
    [InlineData("FlightGuide.Loop")]
    [InlineData("FlightGuide.Desktop")]
    public void Driving_adapters_never_use_the_outbound_ports(string adapter)
    {
        TypesIn(adapter).Should().NotDependOnAny(TypesIn(OutboundPortsNamespace))
            .Because("an adapter that drives the core must not go around it. "
                + "Call a service in Core\\Services or an interface in Core\\Ports\\In, and let the core use the outbound port")
            .Check(Architecture);
    }

    [Fact]
    public void The_claude_tools_program_references_only_the_core_the_mcp_sdk_and_the_base_class_library()
    {
        var others = ToolsAssembly.GetReferencedAssemblies().Select(reference => reference.Name!).Where(name => !IsAllowedForTools(name));

        AssertNone(others, "FlightGuide.ClaudeTools references more than the core, the MCP SDK and the base class library. "
            + "Remove the reference, do the work in the app (src\\FlightGuide), and ask the app for the result over HTTP.");
    }

    [Fact]
    public void The_claude_tools_program_uses_nothing_of_the_core_but_the_tool_texts_and_routes()
    {
        Types().That().ResideInAssembly(ToolsAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(Core).And().AreNot(typeof(ToolTexts), typeof(ToolRoutes)))
            .Because("the tools program only passes questions to the app. "
                + "Do the work in the app (src\\FlightGuide), and ask the app for the result over a route in ToolRoutes")
            .Check(Architecture);
    }

    [Fact]
    public void The_claude_tools_program_owns_no_files_and_no_database()
    {
        Types().That().ResideInAssembly(ToolsAssembly)
            .Should().NotDependOnAny(Types(includeReferenced: true).That().HaveFullNameMatching(FileAndDatabaseTypes))
            .Because("only the app reads and writes FlightGuide's files and databases. "
                + "Do the work in the app (src\\FlightGuide), and ask the app for the result over a route in ToolRoutes")
            .Check(Architecture);
    }

    private static bool IsAllowedForTools(string assembly)
    {
        return assembly.StartsWith("System.", StringComparison.Ordinal)
            || assembly.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal)
            || assembly.StartsWith("ModelContextProtocol", StringComparison.Ordinal)
            || assembly is "FlightGuide.Core" or "netstandard" or "mscorlib";
    }

    /// <summary>The types of a namespace and below. Fails when there are none: a rule about an old name would always pass.</summary>
    private static GivenTypesConjunction TypesIn(string namespaceName)
    {
        var types = Types().That().ResideInNamespaceOrBelow(namespaceName);
        Assert.True(types.GetObjects(Architecture).Any(),
            $"This rule found no types in {namespaceName}, so it checks nothing. Was the folder renamed or removed? Correct the name in ArchitectureTests.cs.");
        return types;
    }

    /// <summary>The names directly below a namespace: "FlightGuide" gives "Sim", "Web", ...</summary>
    private static List<string> FoldersIn(Assembly assembly, string namespaceName)
    {
        return assembly.GetTypes()
            .Select(type => type.Namespace ?? "")
            .Where(name => name.StartsWith(namespaceName + ".", StringComparison.Ordinal))
            .Select(name => name[(namespaceName.Length + 1)..].Split('.')[0])
            .Distinct()
            .ToList();
    }

    private static bool IsPort(Type type) => type.IsInterface && type.Namespace?.StartsWith(PortsNamespace) == true;

    private static bool IsCoreOrBaseClassLibrary(Type type)
    {
        return type.Assembly == Core
            || type.Assembly == typeof(object).Assembly
            || type.Namespace?.StartsWith("System.Collections", StringComparison.Ordinal) == true;
    }

    /// <summary>The type itself plus its array element and generic arguments: IReadOnlyList&lt;Place&gt; gives both.</summary>
    private static IEnumerable<Type> TypesWithin(Type type)
    {
        yield return type;
        var inner = type.HasElementType ? [type.GetElementType()!] : type.GenericTypeArguments;
        foreach (var nested in inner.SelectMany(TypesWithin))
        {
            yield return nested;
        }
    }

    private static void AssertNone(IEnumerable<string> offenders, string whatToDo)
    {
        var found = offenders.ToList();
        Assert.True(found.Count == 0, whatToDo + Environment.NewLine + string.Join(Environment.NewLine, found));
    }
}
