[Components]
Name: "plugins\collage"; Description: {cm:collage}; Types: full custom; Flags: disablenouninstallwarning

[Files]
; The plugin and the libraries only it uses; the build removed its copies of the files Greenshot itself installs
Source: {#PluginDir}\Greenshot.Plugin.Collage\*.dll; DestDir: {app}\Plugins\Greenshot.Plugin.Collage; Components: plugins\collage; Flags: {#DefaultInstallFlags};
Source: {#SolutionDir}\Greenshot.Plugin.Collage\Languages\greenshot.collage.*.ini; DestDir: {app}\Languages; Components: plugins\collage; Flags: {#DefaultInstallFlags};

[CustomMessages]
collage=Collage plug-in (beta)
en.collage=Collage plug-in (beta)
