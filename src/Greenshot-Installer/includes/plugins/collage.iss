[Components]
Name: "plugins\collage"; Description: {cm:collage}; Types: full custom; Flags: disablenouninstallwarning

[Files]
; The plugin and the libraries only it uses; the build removed its copies of the files Greenshot itself installs
Source: {#PluginDir}\Greenshot.Plugin.Collage\*.dll; DestDir: {app}\Plugins\Greenshot.Plugin.Collage; Components: plugins\collage; Flags: {#DefaultInstallFlags};
Source: {#SolutionDir}\Greenshot.Plugin.Collage\Languages\greenshot.collage.*.ini; DestDir: {app}\Languages; Components: plugins\collage; Flags: {#DefaultInstallFlags};

[Registry]
; The collage files open in the collage window, like the other files of Greenshot through {#FileOpener} --file (the plugin takes them
; before the recipes): .gscz is a collage with its images (a zip), .gsct a collage template (JSON, without images)
Root: HKA; Subkey: Software\Classes\.gscz; ValueType: string; ValueName: ""; ValueData: "Greenshot.Collage"; Components: plugins\collage; Flags: uninsdeletevalue uninsdeletekeyifempty noerror
Root: HKA; Subkey: Software\Classes\.gscz\OpenWithProgids; ValueType: string; ValueName: "Greenshot.Collage"; ValueData: ""; Components: plugins\collage; Flags: uninsdeletevalue uninsdeletekeyifempty noerror
Root: HKA; Subkey: Software\Classes\Greenshot.Collage; ValueType: string; ValueName: ""; ValueData: "{cm:collagefile}"; Components: plugins\collage; Flags: uninsdeletekey noerror
Root: HKA; Subkey: Software\Classes\Greenshot.Collage\DefaultIcon; ValueType: string; ValueName: ""; ValueData: """{app}\Greenshot.exe"",0"; Components: plugins\collage; Flags: noerror
Root: HKA; Subkey: Software\Classes\Greenshot.Collage\shell\open\command; ValueType: string; ValueName: ""; ValueData: """{app}\{#FileOpener}"" --file ""%1"""; Components: plugins\collage; Flags: noerror
Root: HKA; Subkey: Software\Classes\.gsct; ValueType: string; ValueName: ""; ValueData: "Greenshot.CollageTemplate"; Components: plugins\collage; Flags: uninsdeletevalue uninsdeletekeyifempty noerror
Root: HKA; Subkey: Software\Classes\.gsct\OpenWithProgids; ValueType: string; ValueName: "Greenshot.CollageTemplate"; ValueData: ""; Components: plugins\collage; Flags: uninsdeletevalue uninsdeletekeyifempty noerror
Root: HKA; Subkey: Software\Classes\Greenshot.CollageTemplate; ValueType: string; ValueName: ""; ValueData: "{cm:collagetemplatefile}"; Components: plugins\collage; Flags: uninsdeletekey noerror
Root: HKA; Subkey: Software\Classes\Greenshot.CollageTemplate\DefaultIcon; ValueType: string; ValueName: ""; ValueData: """{app}\Greenshot.exe"",0"; Components: plugins\collage; Flags: noerror
Root: HKA; Subkey: Software\Classes\Greenshot.CollageTemplate\shell\open\command; ValueType: string; ValueName: ""; ValueData: """{app}\{#FileOpener}"" --file ""%1"""; Components: plugins\collage; Flags: noerror

[CustomMessages]
collage=Collage plug-in (beta)
en.collage=Collage plug-in (beta)
collagefile=Greenshot collage
en.collagefile=Greenshot collage
de.collagefile=Greenshot-Collage
collagetemplatefile=Greenshot collage template
en.collagetemplatefile=Greenshot collage template
de.collagetemplatefile=Greenshot-Collage-Vorlage
