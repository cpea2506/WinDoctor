# Packaging

WinDoctor ships two ways. Neither build is signed, because no code-signing certificate is part of this repository.

- **Zip (recommended).** A self-contained x64 build with a `.sha256` file. Windows SmartScreen may warn about an unsigned download: choose More info, then Run anyway, after comparing the hash.
- **MSIX.** Built with `winapp package <project> --no-sign`. An unsigned MSIX cannot be installed until it is signed: sign it with your own certificate (`winapp package ... --cert <pfx>`) and trust that certificate on the PC first.

Build the zip: `dotnet publish src\WinDoctor -c Release -r win-x64 -p:Platform=x64 --self-contained -p:Version=<x.y.z> -o artifacts\publish-<x.y.z>`.
The release workflow does the same on a tag and takes the release notes from the matching section of `CHANGELOG.md`.