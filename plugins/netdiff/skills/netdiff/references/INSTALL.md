<!-- Generated from docs/INSTALL.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Install

The library is one NuGet package, [Net.Code.DiffMatchPatch](https://www.nuget.org/packages/Net.Code.DiffMatchPatch). It targets .NET 10 and .NET Standard 2.1. Applications on .NET 10 and later use the .NET 10 build; applications on .NET Core 3.0 to .NET 9 use the .NET Standard 2.1 build. It does not run on .NET Framework, which does not implement .NET Standard 2.1.

## Add the package

```bash tab=".NET CLI"
dotnet add package Net.Code.DiffMatchPatch
```

```xml tab="PackageReference"
<ItemGroup>
  <PackageReference Include="Net.Code.DiffMatchPatch" Version="2.2.0" />
</ItemGroup>
```

```xml tab="Central package management"
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="Net.Code.DiffMatchPatch" Version="2.2.0" />
</ItemGroup>

<!-- In the project file -->
<ItemGroup>
  <PackageReference Include="Net.Code.DiffMatchPatch" />
</ItemGroup>
```

## The netdiff command

To review the changes to a file without writing a program, install the command, a .NET tool in a package of its own:

```bash
dotnet tool install --global Net.Code.DiffMatchPatch.Tool
```

It needs the .NET SDK, version 10 or later. [The netdiff command](CLI.md) describes it.

## What comes with the package

- The library, `Net.Code.DiffMatchPatch.dll`, for `net10.0` and `netstandard2.1`. The diff, match and patch types are in the `Net.Code.DiffMatchPatch` namespace; the review API is in `Net.Code.DiffMatchPatch.Review`.
- Two dependencies: `System.Collections.Immutable` and `System.Text.Json`. On .NET 10 and later both are part of the framework, so the package adds no other packages to your application. On .NET Standard 2.1 they come as NuGet packages.
- The `net10.0` build is marked trimmable and compatible with Native AOT.

## The review API is experimental

The types in `Net.Code.DiffMatchPatch.Review` are marked `[Experimental("DMP0001")]`. Their API can still change in a 2.x minor version. Code that uses them gets the compiler error `DMP0001` until you suppress it. Suppress it for a whole project in the project file:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);DMP0001</NoWarn>
</PropertyGroup>
```

Or suppress it for one file, or part of a file, in the source:

```csharp fragment
#pragma warning disable DMP0001
```

The diff, match and patch types in `Net.Code.DiffMatchPatch` are not experimental.

## Versions

This site describes version 2.2.0. The package follows semantic versioning, except for the experimental review API. The [release notes](https://co-creative.github.io/netdiff/RELEASE_NOTES.md) say what changed in each version.

## Licence

Net.Code.DiffMatchPatch is licensed under the Apache License 2.0, like the diff-match-patch library it derives from.

## Where to go next

The [quickstart](https://co-creative.github.io/netdiff/QUICKSTART.md) compares two texts, makes a patch and applies it, in one small program.
