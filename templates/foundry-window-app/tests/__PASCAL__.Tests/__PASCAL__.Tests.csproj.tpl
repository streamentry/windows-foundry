<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" PrivateAssets="all" />
    <ProjectReference Include="../../src/__PASCAL__.Core/__PASCAL__.Core.csproj" />
    <ProjectReference Include="../../../../libs/Foundry.Storage/Foundry.Storage.csproj" />
  </ItemGroup>
</Project>
