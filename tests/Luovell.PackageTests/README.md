# Luovell.PackageTests

Package-level contract tests. They run `dotnet pack` on every project under `src/` and check what comes out:

- which packages exist, and which assemblies each one carries per target framework;
- the identity (name and public key token) of every shipped assembly;
- the packages each package depends on;
- that a module package carries the same assembly builds as the package it replaces.

The expectations are in `ExpectedPackages.cs`. Changing a row is a decision about packages that users have installed:
say so in the pull request.

## Run

```console
dotnet test tests/Luovell.PackageTests
```

The tests pack every project, so they take a few minutes the first time. They need to restore
`Apache.Luovell 0.1.0-incubating` (a dependency of the compatibility packages) from a feed that has it.

## Skip them while iterating

```console
dotnet test --filter "Category!=Package"
```
