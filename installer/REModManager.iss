#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\dist\win-x64"
#endif

#ifndef OutputDir
  #define OutputDir "..\out"
#endif

[Setup]
AppId={{8E4C7D2A-3B51-4F90-9A12-6C7E5B8D2F01}}
AppName=REModManager
AppVersion={#AppVersion}
AppPublisher=FeronZerbana
DefaultDirName={localappdata}\Programs\REModManager
DefaultGroupName=REModManager
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=REModManager-{#AppVersion}-win-x64-setup
SetupIconFile=..\Icon.ico
UninstallDisplayIcon={app}\REModManager.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesEnvironment=yes
ChangesAssociations=yes
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "addtopath"; Description: "Add rescript CLI to your user PATH"; GroupDescription: "Command-line tool:"
Name: "associate"; Description: "Associate .rescript files with REModManager"; GroupDescription: "File associations:"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\REModManager"; Filename: "{app}\REModManager.exe"
Name: "{autodesktop}\REModManager"; Filename: "{app}\REModManager.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; Tasks: addtopath; Check: NeedsAddPath(ExpandConstant('{app}'))
Root: HKCU; Subkey: "Software\Classes\.rescript"; ValueType: string; ValueName: ""; ValueData: "REModManager.Rescript"; Flags: uninsdeletevalue; Tasks: associate
Root: HKCU; Subkey: "Software\Classes\REModManager.Rescript"; ValueType: string; ValueName: ""; ValueData: "REModManager Rescript Package"; Flags: uninsdeletekey; Tasks: associate
Root: HKCU; Subkey: "Software\Classes\REModManager.Rescript\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\REModManager.exe,0"; Tasks: associate
Root: HKCU; Subkey: "Software\Classes\REModManager.Rescript\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\REModManager.exe"" ""%1"""; Tasks: associate

[Run]
Filename: "{app}\REModManager.exe"; Description: "Launch REModManager"; Flags: nowait postinstall skipifsilent

[Code]
function NeedsAddPath(Param: string): Boolean;
var
  OrigPath: string;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OrigPath) then
  begin
    Result := True;
    exit;
  end;
  Result := Pos(';' + Uppercase(Param) + ';', ';' + Uppercase(OrigPath) + ';') = 0;
end;

procedure RemoveFromUserPath(Dir: string);
var
  OrigPath: string;
  Updated: string;
  P: Integer;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', OrigPath) then
    exit;

  Updated := ';' + OrigPath + ';';
  P := Pos(';' + Uppercase(Dir) + ';', Uppercase(Updated));
  while P > 0 do
  begin
    Delete(Updated, P, Length(Dir) + 1);
    P := Pos(';' + Uppercase(Dir) + ';', Uppercase(Updated));
  end;

  if (Length(Updated) > 0) and (Updated[1] = ';') then
    Delete(Updated, 1, 1);
  if (Length(Updated) > 0) and (Updated[Length(Updated)] = ';') then
    Delete(Updated, Length(Updated), 1);

  if Updated <> OrigPath then
    RegWriteExpandStringValue(HKEY_CURRENT_USER, 'Environment', 'Path', Updated);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RemoveFromUserPath(ExpandConstant('{app}'));
end;
