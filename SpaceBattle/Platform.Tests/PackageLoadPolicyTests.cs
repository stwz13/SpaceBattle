using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Platform.Contracts;
using Platform.Loader;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class PackageLoadPolicyTests
{
    [Fact]
    public void Native_resolution_loads_an_explicit_library_and_defers_unknown_names()
    {
        var entry = typeof(EchoModule.Echo).Assembly;
        var context = new PackageLoadContext(entry.Location, true);
        try
        {
            var package = context.Read(entry.Location, false);
            Assert.False(NativeLibrary.TryLoad("Unavailable.Package.Native", package, null, out _));
            var path = OperatingSystem.IsWindows()
                ? Path.Combine(Environment.SystemDirectory, "kernel32.dll")
                : Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(),
                    OperatingSystem.IsMacOS() ? "libSystem.Native.dylib" : "libSystem.Native.so");
            var library = NativeLibrary.Load(path, package, null);
            try { Assert.NotEqual(nint.Zero, library); }
            finally { NativeLibrary.Free(library); }
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void Private_dependency_is_loaded_from_the_packages_own_directory()
    {
        var entry = typeof(PackageLoadPolicyTests).Assembly;
        var dependency = typeof(ProfileBuilder).Assembly;
        var context = new PackageLoadContext(entry.Location, true);
        try
        {
            var loaded = context.LoadFromAssemblyName(dependency.GetName());
            Assert.Same(context, AssemblyLoadContext.GetLoadContext(loaded));
            Assert.NotSame(dependency, loaded);
            Assert.Equal(dependency.Location, loaded.Location);
        }
        finally { context.Unload(); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Package_context_loads_entry_and_shares_an_explicit_dependency(bool memory)
    {
        var entry = typeof(EchoModule.Echo).Assembly;
        var dependency = typeof(ProfileBuilder).Assembly;
        var context = new PackageLoadContext(entry.Location, true,
            name => name.Name == dependency.GetName().Name ? dependency : null);
        try
        {
            var loaded = context.Read(entry.Location, memory);
            Assert.Same(context, AssemblyLoadContext.GetLoadContext(loaded));
            Assert.NotSame(entry, loaded);
            Assert.Same(dependency, context.LoadFromAssemblyName(dependency.GetName()));
            Assert.Same(typeof(IApplicationModule).Assembly,
                context.LoadFromAssemblyName(typeof(IApplicationModule).Assembly.GetName()));
            Assert.Throws<FileNotFoundException>(() => context.LoadFromAssemblyName(new AssemblyName("Unavailable.Package.Dependency")));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void Package_refuses_wrong_assembly_name_even_when_the_checksum_matches()
    {
        var entry = typeof(EchoModule.Echo).Assembly;
        var digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(entry.Location)));
        var identity = new PackageIdentity(entry.GetName().Name!, entry.GetName().Version!.ToString(), digest);
        Assert.Throws<InvalidDataException>(() => ApplicationPackage.Open(entry.Location, identity with { Id = "missing" }));
        using var package = ApplicationPackage.Open(entry.Location, identity);
        Assert.Equal("echo", Assert.Single(package.Modules).Id);
    }
}
