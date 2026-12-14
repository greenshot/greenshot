[Components]
Name: "plugins\greenboard"; Description: {cm:greenboard}; Types: full custom; Flags: disablenouninstallwarning

[Files]
; The plugin and the libraries only it uses; the build removed its copies of the files Greenshot itself installs
Source: {#PluginDir}\Greenshot.Plugin.GreenBoard\*.dll; DestDir: {app}\Plugins\Greenshot.Plugin.GreenBoard; Components: plugins\greenboard; Flags: {#DefaultInstallFlags};
Source: {#SolutionDir}\Greenshot.Plugin.GreenBoard\Languages\greenshot.greenboard.*.ini; DestDir: {app}\Languages; Components: plugins\greenboard; Flags: {#DefaultInstallFlags};
; The licenses of SkiaSharp (the animations)
Source: {#SolutionDir}\Greenshot.Plugin.GreenBoard\Licenses\*; DestDir: {app}\Plugins\Greenshot.Plugin.GreenBoard\Licenses; Components: plugins\greenboard; Flags: {#DefaultInstallFlags};

[UninstallDelete]
// The downloaded animation player (libSkiaSharp.dll) next to greenshot.ini; the Animations folder holds the user's own files and stays
Type: filesandordirs; Name: "{userappdata}\Greenshot\Skia"

[CustomMessages]
greenboard=GreenBoard plug-in (beta)
en.greenboard=GreenBoard plug-in (beta)
