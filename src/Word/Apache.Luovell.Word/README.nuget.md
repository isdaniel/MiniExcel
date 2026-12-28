# Apache Luovell Word (incubating)

The Word module of Apache Luovell (incubating). It bundles the assembly `MiniWord` for filling docx templates without COM or interop.

This package has no entry API of its own yet. Use the existing `MiniWord` types.

When filling a DOCX template, MiniWord accepts up to 64 MiB uncompressed per ZIP entry and 256 MiB uncompressed across the input archive. If either limit is exceeded, MiniWord throws `InvalidDataException`.

## Incubation disclaimer

Apache Luovell is an effort undergoing incubation at The Apache Software Foundation (ASF), sponsored by the Apache Incubator. Incubation is required of all newly accepted projects until a further review indicates that the infrastructure, communications, and decision-making process have stabilized in a manner consistent with other successful ASF projects. While incubation status is not necessarily a reflection of the completeness or stability of the code, it does indicate that the project has yet to be fully endorsed by the ASF.

## Install

```console
dotnet add package Apache.Luovell.Word --version 0.1.0-incubating
```

For project information, visit [github.com/apache/luovell](https://github.com/apache/luovell).
