"""Export both frozen-six-slot GH sources and optional native regression wrappers.

Run through the project Pixi environment. The destination must be new; existing
GH archives, libraries and test evidence are never replaced by this exporter.
"""
import argparse
from pathlib import Path


def export_sources(destination, test_wrappers=False):
    """Derive GROUP and VARIABLE scripts from one audited extraction source."""
    source = (Path(__file__).resolve().parents[1] / 'room/xslot_body_proxy.cs').read_text(encoding='utf-8')
    destination.mkdir(parents=True, exist_ok=False)
    for role in ('Group', 'Variable'):
        text = source.replace('const string Mode = "GroupProxyGeometry";',
                              'const string Mode = "' + role + 'ProxyGeometry";')
        if role == 'Variable':
            text = text.replace('ref object GroupProxyGeometry', 'ref object VariableProxyGeometry')
            text = text.replace('GroupProxyGeometry =', 'VariableProxyGeometry =')
        (destination / ('Frame' + role + 'Proxy.cs.txt')).write_text(text, encoding='utf-8')
        if test_wrappers:
            wrapper = text.replace('Script_Instance : GH_ScriptInstance', 'NativeFrame' + role)
            wrapper = wrapper.replace('private void RunScript(', 'public void RunScript(')
            (destination / ('NativeFrame' + role + '.cs')).write_text(wrapper, encoding='utf-8')
    if test_wrappers:
        # Runtime tests execute in Rhino; references are installed dependencies,
        # not copied plugin binaries or a replacement scientific implementation.
        (destination / 'NativeFrame.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0-windows</TargetFramework><AssemblyName>NativeFrameRepair</AssemblyName><UseWindowsForms>true</UseWindowsForms></PropertyGroup>
<ItemGroup><Reference Include="RhinoCommon"><HintPath>D:/PROSW/Rhino 8/System/RhinoCommon.dll</HintPath><Private>false</Private></Reference><Reference Include="Grasshopper"><HintPath>D:/PROSW/Rhino 8/Plug-ins/Grasshopper/Grasshopper.dll</HintPath><Private>false</Private></Reference></ItemGroup>
</Project>
''', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--test-wrappers', action='store_true')
    args = parser.parse_args()
    export_sources(args.output, args.test_wrappers)
    print(args.output)
