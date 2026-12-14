# Install

Net.Code.DiffMatchPatch is one NuGet package, [Net.Code.DiffMatchPatch](https://www.nuget.org/packages/Net.Code.DiffMatchPatch). It targets .NET Standard 2.1, so it runs on .NET Core 3.0 and later, including every current .NET version. It does not run on .NET Framework, which does not implement .NET Standard 2.1.

## Add the package

```bash tab=".NET CLI"
dotnet add package Net.Code.DiffMatchPatch
```

```xml tab="PackageReference"
<ItemGroup>
  <PackageReference Include="Net.Code.DiffMatchPatch" Version="1.0.0" />
</ItemGroup>
```

```xml tab="Central package management"
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="Net.Code.DiffMatchPatch" Version="1.0.0" />
</ItemGroup>

<!-- In the project file -->
<ItemGroup>
  <PackageReference Include="Net.Code.DiffMatchPatch" />
</ItemGroup>
```

## What comes with the package

- The library, `Net.Code.DiffMatchPatch.dll`, for `netstandard2.1`. Every type is in the `Net.Code.DiffMatchPatch` namespace.
- One dependency: `System.Collections.Immutable`.

## Licence

Net.Code.DiffMatchPatch is licensed under the Apache License 2.0, like the diff-match-patch library it derives from.
