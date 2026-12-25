# Immutable Framework validation image: .NET SDK plus Python for provenance/package tooling.
# The base SDK already supplies .NET; Python is installed once at image build time.
# Doxygen is installed for API documentation generation.
FROM mcr.microsoft.com/dotnet/sdk:10.0.301@sha256:ea8bde36c11b6e7eec2656d0e59101d4462f6bd630730f2c8201ed0572b295d5

LABEL org.opencontainers.image.title="Heretical Framework CI" \
      org.opencontainers.image.description="Pinned .NET SDK, Python, and Doxygen for Framework validation" \
      org.opencontainers.image.vendor="Heretical Solutions" \
      heretical.ci.dotnet-version="10.0.301" \
      heretical.ci.python-version="3.12.3" \
      heretical.ci.base-digest="sha256:ea8bde36c11b6e7eec2656d0e59101d4462f6bd630730f2c8201ed0572b295d5"

SHELL ["/bin/bash", "-euxo", "pipefail", "-c"]

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        python3=3.12.3-0ubuntu2.1 \
        python3-minimal=3.12.3-0ubuntu2.1 \
        python3.12=3.12.3-1ubuntu0.19 \
        python3.12-minimal=3.12.3-1ubuntu0.19 \
        doxygen=1.9.8+ds-2ubuntu0.1 \
    && rm -rf /var/lib/apt/lists/*

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    PYTHONUNBUFFERED=1

LABEL heretical.ci.net8-ref-pack-version="8.0.28" \
      org.opencontainers.image.description="Pinned .NET SDK with net8.0 reference packs and Python for Framework validation"

# Pre-seed the .NET 8 reference packs the SDK does not bundle.
#
# The package-consumer verification restores with a CLEARED packageSources set and only
# `artifacts/packages` as a source, so it must resolve framework reference packs WITHOUT
# NuGet.org. SDK 10.0.301 bundles only the 10.0.x packs under /usr/share/dotnet/packs; the
# net8.0 consumer target additionally needs the 8.0.28 targeting and runtime-host packs, or
# restore fails with NU1101. Fetch them once here (image-build network is permitted) and
# install them into the SDK packs folder, exactly as a machine with the .NET 8 SDK present
# would. Versions and package SHA-256 hashes are pinned; no NuGet source is added at
# consumer-restore time and no NuGet cache is retained in the image.
ARG NET8_REF_PACK_VERSION=8.0.28
ARG NETCORE_APP_REF_SHA256=910eaf9c1018f405a42b7eae491d327fdfe09a8218c9627a919d6bf476c51e05
ARG ASPNETCORE_APP_REF_SHA256=f3aaf24f911b1770af8354fa77fd7f677a0722fc121dac60b20197043b4cd576
ARG NETCORE_APP_HOST_SHA256=fc3476144f19b54ba3eea21a8be3053bb37120e0f9fe9eb3cc0008ffe349da01
RUN set -eux; \
    probe=/tmp/refpack-probe; \
    mkdir -p "$probe"; \
    printf '%s\n' \
      '<?xml version="1.0" encoding="utf-8"?>' \
      '<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>' \
      > "$probe/NuGet.config"; \
    printf '%s\n' '<Project />' > "$probe/Directory.Build.props"; \
    printf '%s\n' '<Project />' > "$probe/Directory.Packages.props"; \
    printf '%s\n' \
      '<Project Sdk="Microsoft.NET.Sdk">' \
      '  <PropertyGroup>' \
      '    <TargetFramework>net10.0</TargetFramework>' \
      '    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>' \
      '    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>' \
      '    <NuGetAudit>false</NuGetAudit>' \
      '  </PropertyGroup>' \
      '  <ItemGroup>' \
      "    <PackageDownload Include=\"Microsoft.NETCore.App.Ref\" Version=\"[$NET8_REF_PACK_VERSION]\" />" \
      "    <PackageDownload Include=\"Microsoft.AspNetCore.App.Ref\" Version=\"[$NET8_REF_PACK_VERSION]\" />" \
      "    <PackageDownload Include=\"Microsoft.NETCore.App.Host.linux-x64\" Version=\"[$NET8_REF_PACK_VERSION]\" />" \
      '  </ItemGroup>' \
      '</Project>' \
      > "$probe/RefPackProbe.csproj"; \
    NUGET_PACKAGES="$probe/packages" dotnet restore "$probe/RefPackProbe.csproj" --configfile "$probe/NuGet.config"; \
    echo "$NETCORE_APP_REF_SHA256  $probe/packages/microsoft.netcore.app.ref/$NET8_REF_PACK_VERSION/microsoft.netcore.app.ref.$NET8_REF_PACK_VERSION.nupkg" | sha256sum -c -; \
    echo "$ASPNETCORE_APP_REF_SHA256  $probe/packages/microsoft.aspnetcore.app.ref/$NET8_REF_PACK_VERSION/microsoft.aspnetcore.app.ref.$NET8_REF_PACK_VERSION.nupkg" | sha256sum -c -; \
    echo "$NETCORE_APP_HOST_SHA256  $probe/packages/microsoft.netcore.app.host.linux-x64/$NET8_REF_PACK_VERSION/microsoft.netcore.app.host.linux-x64.$NET8_REF_PACK_VERSION.nupkg" | sha256sum -c -; \
    install_pack() { \
      src="$probe/packages/$1/$NET8_REF_PACK_VERSION"; \
      dst="/usr/share/dotnet/packs/$2/$NET8_REF_PACK_VERSION"; \
      test -d "$src"; \
      mkdir -p "$dst"; \
      cp -a "$src/." "$dst/"; \
    }; \
    install_pack microsoft.netcore.app.ref Microsoft.NETCore.App.Ref; \
    install_pack microsoft.aspnetcore.app.ref Microsoft.AspNetCore.App.Ref; \
    install_pack microsoft.netcore.app.host.linux-x64 Microsoft.NETCore.App.Host.linux-x64; \
    rm -rf "$probe"

# Hermetic self-test: reproduce the consumer restore with NO usable NuGet source, so the
# seeded packs must resolve from /usr/share/dotnet/packs. Fails the image build if the SDK's
# net8.0 default pack version and the seeded version ever diverge, or if seeding is wrong.
RUN set -eux; \
    probe=/tmp/consumer-self-test; \
    mkdir -p "$probe" "$probe/empty-source"; \
    printf '%s\n' \
      '<?xml version="1.0" encoding="utf-8"?>' \
      '<configuration><packageSources><clear /></packageSources></configuration>' \
      > "$probe/NuGet.config"; \
    printf '%s\n' '<Project />' > "$probe/Directory.Build.props"; \
    printf '%s\n' '<Project />' > "$probe/Directory.Packages.props"; \
    printf '%s\n' \
      '<Project Sdk="Microsoft.NET.Sdk">' \
      '  <PropertyGroup>' \
      '    <OutputType>Exe</OutputType>' \
      '    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>' \
      '    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>' \
      '  </PropertyGroup>' \
      '</Project>' \
      > "$probe/PackageConsumer.csproj"; \
    printf '%s\n' 'System.Console.WriteLine("consumer-self-test");' > "$probe/Program.cs"; \
    dotnet restore "$probe/PackageConsumer.csproj" \
      --configfile "$probe/NuGet.config" --source "$probe/empty-source" \
      --packages "$probe/packages"; \
    rm -rf "$probe"

RUN test "$(dotnet --version)" = "10.0.301" \
    && test "$(python3 --version)" = "Python 3.12.3" \
    && test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Ref/${NET8_REF_PACK_VERSION}" \
    && test -d "/usr/share/dotnet/packs/Microsoft.AspNetCore.App.Ref/${NET8_REF_PACK_VERSION}" \
    && test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Host.linux-x64/${NET8_REF_PACK_VERSION}"
