Option Explicit

' ==========================================================================================
' MBI Add-in Installer - Improved Version
' ==========================================================================================
' Features:
'   - Smart path handling (OneDrive/Google Drive/Network paths)
'   - Version checking before update
'   - PowerShell extraction with Shell.Application fallback
'   - Retry logic with timeout on HTTP requests
'   - ADODB.Stream for efficient binary file writing
'   - Recursive VSTO finder using FileSystemObject
'   - Comprehensive error handling with logging
'   - Automatic temp file cleanup
' ==========================================================================================

' --- Constants ---
Private Const APP_NAME          As String = "MBI Add-in"
Private Const VERSION_URL       As String = "https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/refs/heads/main/Xadd-in/json/version.json"
Private Const MAX_HTTP_RETRIES  As Long = 3
Private Const EXTRACT_TIMEOUT   As Long = 120  ' seconds
Private Const HTTP_RESOLVE_MS   As Long = 5000
Private Const HTTP_CONNECT_MS   As Long = 5000
Private Const HTTP_SEND_MS      As Long = 10000
Private Const HTTP_RECEIVE_MS   As Long = 60000

' --- Windows API for ShellExecute ---
#If VBA7 Then
    Private Declare PtrSafe Function ShellExecute Lib "shell32.dll" Alias "ShellExecuteA" _
        (ByVal hwnd As LongPtr, ByVal lpOperation As String, ByVal lpFile As String, _
         ByVal lpParameters As String, ByVal lpDirectory As String, ByVal nShowCmd As Long) As LongPtr
#Else
    Private Declare Function ShellExecute Lib "shell32.dll" Alias "ShellExecuteA" _
        (ByVal hwnd As Long, ByVal lpOperation As String, ByVal lpFile As String, _
         ByVal lpParameters As String, ByVal lpDirectory As String, ByVal nShowCmd As Long) As Long
#End If

' ==========================================================================================
' MAIN ENTRY POINT
' ==========================================================================================
Sub StartMBIUpdate()
    Dim currentStep     As String
    Dim folderPath      As String
    Dim savePath        As String
    Dim vstoPath        As String
    Dim downloadUrl     As String
    Dim remoteVersion   As String
    Dim localVersion    As String
    Dim jsonResponse    As String
    Dim http            As Object
    
    On Error GoTo ErrorHandler
    
    ' -------------------------------------------------------
    ' STEP 1: Initialize paths and cleanup previous files
    ' -------------------------------------------------------
    currentStep = "INIT"
    folderPath = GetSafeWorkingFolder()
    savePath = folderPath & "package.zip"
    
    ' Cleanup leftover files from previous run
    CleanupFolder folderPath
    CreateFolderIfNeeded folderPath
    
    UpdateStatus "Initializing..."
    WriteLog folderPath, "=== Update started at " & Now & " ==="
    WriteLog folderPath, "Working folder: " & folderPath
    
    ' -------------------------------------------------------
    ' STEP 2: Check remote version
    ' -------------------------------------------------------
    currentStep = "VERSION_CHECK"
    UpdateStatus "Checking for updates..."
    
    Set http = HttpGet(VERSION_URL)
    
    If http Is Nothing Then
        UpdateStatus "Connection failed after " & MAX_HTTP_RETRIES & " retries."
        WriteLog folderPath, "ERROR [VERSION_CHECK]: Connection failed after retries."
        GoTo ExitPoint
    End If
    
    If http.Status <> 200 Then
        UpdateStatus "Server error (Code: " & http.Status & ")"
        WriteLog folderPath, "ERROR [VERSION_CHECK]: HTTP " & http.Status
        GoTo ExitPoint
    End If
    
    jsonResponse = http.ResponseText
    WriteLog folderPath, "Version JSON received: " & Left(jsonResponse, 200)
    
    downloadUrl = ParseJsonValue(jsonResponse, "url")
    remoteVersion = ParseJsonValue(jsonResponse, "version")
    
    If downloadUrl = "" Then
        UpdateStatus "Error - Download URL not found in version.json"
        WriteLog folderPath, "ERROR [VERSION_CHECK]: 'url' key not found in JSON."
        GoTo ExitPoint
    End If
    
    ' Compare with local version
    localVersion = GetLocalVersion()
    WriteLog folderPath, "Local version: " & IIf(localVersion = "", "(none)", localVersion)
    WriteLog folderPath, "Remote version: " & IIf(remoteVersion = "", "(unknown)", remoteVersion)
    
    If remoteVersion <> "" And localVersion <> "" Then
        If remoteVersion = localVersion Then
            UpdateStatus "Already up to date (v" & localVersion & ")"
            WriteLog folderPath, "No update needed. Versions match."
            GoTo ExitPoint
        End If
    End If
    
    ' -------------------------------------------------------
    ' STEP 3: Download package
    ' -------------------------------------------------------
    currentStep = "DOWNLOAD"
    UpdateStatus "Downloading update..."
    
    Set http = HttpGet(downloadUrl)
    
    If http Is Nothing Then
        UpdateStatus "Download failed after " & MAX_HTTP_RETRIES & " retries."
        WriteLog folderPath, "ERROR [DOWNLOAD]: Failed after retries."
        GoTo ExitPoint
    End If
    
    If http.Status <> 200 Then
        UpdateStatus "Download failed (Code: " & http.Status & ")"
        WriteLog folderPath, "ERROR [DOWNLOAD]: HTTP " & http.Status
        GoTo ExitPoint
    End If
    
    ' Write binary data using ADODB.Stream (memory efficient)
    currentStep = "SAVE_FILE"
    If Not SaveBinaryToFile(http.ResponseBody, savePath) Then
        UpdateStatus "Error - Could not save downloaded file."
        WriteLog folderPath, "ERROR [SAVE_FILE]: Failed to write " & savePath
        GoTo ExitPoint
    End If
    
    WriteLog folderPath, "Download saved: " & savePath
    
    ' -------------------------------------------------------
    ' STEP 4: Extract ZIP
    ' -------------------------------------------------------
    currentStep = "EXTRACT"
    UpdateStatus "Extracting files..."
    
    If Not ExtractZip(savePath, folderPath, folderPath) Then
        UpdateStatus "Error - Extraction failed."
        WriteLog folderPath, "ERROR [EXTRACT]: All extraction methods failed."
        GoTo ExitPoint
    End If
    
    WriteLog folderPath, "Extraction completed."
    
    ' -------------------------------------------------------
    ' STEP 5: Find and launch .vsto
    ' -------------------------------------------------------
    currentStep = "FIND_VSTO"
    UpdateStatus "Locating installer..."
    
    vstoPath = FindVstoRecursive(folderPath)
    
    If vstoPath = "" Then
        UpdateStatus "Error - .vsto file not found in package."
        WriteLog folderPath, "ERROR [FIND_VSTO]: No .vsto file found."
        GoTo ExitPoint
    End If
    
    WriteLog folderPath, "VSTO found: " & vstoPath
    
    ' -------------------------------------------------------
    ' STEP 6: Launch installer
    ' -------------------------------------------------------
    currentStep = "INSTALL"
    UpdateStatus "Launching installer..."
    
    ShellExecute 0, "open", vstoPath, "", "", 1
    
    ' Save new version after successful launch
    If remoteVersion <> "" Then
        SaveLocalVersion remoteVersion
        WriteLog folderPath, "Version updated to: " & remoteVersion
    End If
    
    WriteLog folderPath, "=== Update completed successfully ==="
    
    ' Clear status after delay
    Application.OnTime Now + TimeValue("00:00:05"), "ClearStatusBar"

ExitPoint:
    Set http = Nothing
    Exit Sub

ErrorHandler:
    Dim errMsg As String
    errMsg = "Error [" & currentStep & "]: " & Err.Description & " (Code: " & Err.Number & ")"
    UpdateStatus errMsg
    WriteLog folderPath, "FATAL " & errMsg
    Resume ExitPoint
End Sub


' ==========================================================================================
' PATH HANDLING - Safe working folder resolution
' ==========================================================================================

Function GetSafeWorkingFolder() As String
    Dim basePath As String
    
    ' Strategy 1: Use LOCALAPPDATA (best for persistent app data)
    basePath = Environ$("LOCALAPPDATA")
    If basePath <> "" Then
        GetSafeWorkingFolder = basePath & "\MBI_Addin_Update\"
        Exit Function
    End If
    
    ' Strategy 2: Fallback to TEMP
    basePath = Environ$("Temp")
    If basePath <> "" Then
        GetSafeWorkingFolder = basePath & "\MBI_Addin_Update\"
        Exit Function
    End If
    
    ' Strategy 3: Last resort - USERPROFILE
    basePath = Environ$("USERPROFILE")
    GetSafeWorkingFolder = basePath & "\MBI_Addin_Update\"
End Function

Function ResolveLocalPath() As String
    Dim wbPath As String
    wbPath = ThisWorkbook.Path
    
    ' Already a local path
    If Left(wbPath, 2) = "\\" Or Mid(wbPath, 2, 1) = ":" Then
        ResolveLocalPath = wbPath
        Exit Function
    End If
    
    ' OneDrive URL pattern: https://d.docs.live.net/...
    If InStr(1, wbPath, "https://", vbTextCompare) > 0 Then
        Dim oneDrivePath As String
        oneDrivePath = GetOneDriveLocalPath()
        
        If oneDrivePath <> "" Then
            Dim parts() As String
            parts = Split(Replace(wbPath, "/", "\"), "\")
            
            Dim i As Long, relativePath As String
            relativePath = ""
            If UBound(parts) >= 4 Then
                For i = 4 To UBound(parts)
                    relativePath = relativePath & "\" & parts(i)
                Next i
            End If
            
            Dim fullLocalPath As String
            fullLocalPath = oneDrivePath & relativePath
            
            If Dir(fullLocalPath, vbDirectory) <> "" Then
                ResolveLocalPath = fullLocalPath
                Exit Function
            End If
        End If
    End If
    
    ResolveLocalPath = ""
End Function

Function GetOneDriveLocalPath() As String
    Dim testPaths As Variant
    Dim i As Long
    
    testPaths = Array( _
        Environ$("OneDrive"), _
        Environ$("OneDriveCommercial"), _
        Environ$("OneDriveConsumer"), _
        Environ$("USERPROFILE") & "\OneDrive", _
        Environ$("USERPROFILE") & "\OneDrive - " & Environ$("USERDOMAIN") _
    )
    
    For i = LBound(testPaths) To UBound(testPaths)
        If testPaths(i) <> "" Then
            If Dir(CStr(testPaths(i)), vbDirectory) <> "" Then
                GetOneDriveLocalPath = CStr(testPaths(i))
                Exit Function
            End If
        End If
    Next i
End Function


' ==========================================================================================
' HTTP - Unified request with retry and timeout
' ==========================================================================================

Function HttpGet(url As String) As Object
    Dim http As Object
    Dim attempt As Long
    
    For attempt = 1 To MAX_HTTP_RETRIES
        On Error Resume Next
        
        Set http = CreateObject("MSXML2.ServerXMLHTTP.6.0")
        http.setTimeouts HTTP_RESOLVE_MS, HTTP_CONNECT_MS, HTTP_SEND_MS, HTTP_RECEIVE_MS
        http.Open "GET", url, False
        http.Send
        
        If Err.Number = 0 And http.Status = 200 Then
            On Error GoTo 0
            Set HttpGet = http
            Exit Function
        End If
        
        On Error GoTo 0
        
        If attempt < MAX_HTTP_RETRIES Then
            UpdateStatus "Connection attempt " & attempt & " failed. Retrying..."
            Application.Wait Now + TimeValue("00:00:02")
        End If
        
        Set http = Nothing
    Next attempt
    
    ' Return last attempt even if failed (caller checks .Status)
    Set http = CreateObject("MSXML2.ServerXMLHTTP.6.0")
    On Error Resume Next
    http.setTimeouts HTTP_RESOLVE_MS, HTTP_CONNECT_MS, HTTP_SEND_MS, HTTP_RECEIVE_MS
    http.Open "GET", url, False
    http.Send
    On Error GoTo 0
    
    Set HttpGet = http
End Function


' ==========================================================================================
' FILE I/O - Binary save using ADODB.Stream
' ==========================================================================================

Function SaveBinaryToFile(responseBody As Variant, filePath As String) As Boolean
    On Error GoTo SaveError
    
    Dim stream As Object
    Set stream = CreateObject("ADODB.Stream")
    stream.Type = 1  ' adTypeBinary
    stream.Open
    stream.Write responseBody
    stream.SaveToFile filePath, 2  ' adSaveCreateOverWrite
    stream.Close
    Set stream = Nothing
    
    SaveBinaryToFile = True
    Exit Function

SaveError:
    SaveBinaryToFile = False
    On Error Resume Next
    If Not stream Is Nothing Then stream.Close
    Set stream = Nothing
End Function


' ==========================================================================================
' ZIP EXTRACTION - PowerShell first, Shell.Application fallback
' ==========================================================================================

Function ExtractZip(zipPath As String, destPath As String, logFolder As String) As Boolean
    
    ' --- Method 1: PowerShell Expand-Archive ---
    On Error Resume Next
    
    Dim psCmd As String
    psCmd = "powershell -NoProfile -ExecutionPolicy Bypass -Command """ & _
            "Expand-Archive -LiteralPath '" & zipPath & "' -DestinationPath '" & destPath & "' -Force" & _
            """"
    
    WriteLog logFolder, "Trying PowerShell extraction..."
    
    Dim wshShell As Object
    Set wshShell = CreateObject("WScript.Shell")
    Dim exitCode As Long
    exitCode = wshShell.Run(psCmd, 0, True)
    Set wshShell = Nothing
    
    If Err.Number = 0 And exitCode = 0 Then
        If HasFilesInFolder(destPath) Then
            On Error GoTo 0
            WriteLog logFolder, "PowerShell extraction succeeded."
            ExtractZip = True
            Exit Function
        End If
    End If
    
    WriteLog logFolder, "PowerShell failed (exit: " & exitCode & ", err: " & Err.Description & "). Trying Shell.Application..."
    Err.Clear
    On Error GoTo 0
    
    ' --- Method 2: Shell.Application with wait loop ---
    On Error Resume Next
    
    Dim shellApp As Object
    Set shellApp = CreateObject("Shell.Application")
    
    Dim destFolder As Object
    Set destFolder = shellApp.Namespace(CVar(destPath))
    
    Dim zipFolder As Object
    Set zipFolder = shellApp.Namespace(CVar(zipPath))
    
    If destFolder Is Nothing Or zipFolder Is Nothing Then
        WriteLog logFolder, "Shell.Application: Could not open zip or destination."
        ExtractZip = False
        Exit Function
    End If
    
    destFolder.CopyHere zipFolder.Items, 16 + 4 + 1024
    
    Dim waitStart As Double
    waitStart = Timer
    
    Do
        Application.Wait Now + TimeValue("00:00:01")
        DoEvents
        
        If HasFilesInFolder(destPath) Then
            WriteLog logFolder, "Shell.Application extraction succeeded."
            ExtractZip = True
            Exit Function
        End If
        
        Dim elapsed As Double
        elapsed = Timer - waitStart
        If elapsed < 0 Then elapsed = elapsed + 86400
        
    Loop While elapsed < EXTRACT_TIMEOUT
    
    On Error GoTo 0
    
    WriteLog logFolder, "Shell.Application: Timeout after " & EXTRACT_TIMEOUT & " seconds."
    ExtractZip = False
End Function

Function HasFilesInFolder(folderPath As String) As Boolean
    On Error Resume Next
    Dim fso As Object
    Set fso = CreateObject("Scripting.FileSystemObject")
    
    If Not fso.FolderExists(folderPath) Then
        HasFilesInFolder = False
        Exit Function
    End If
    
    Dim folder As Object
    Set folder = fso.GetFolder(folderPath)
    
    If folder.SubFolders.Count > 0 Then
        HasFilesInFolder = True
        Exit Function
    End If
    
    Dim f As Object
    For Each f In folder.Files
        If LCase(fso.GetExtensionName(f.Name)) <> "zip" Then
            HasFilesInFolder = True
            Exit Function
        End If
    Next
    
    HasFilesInFolder = False
End Function


' ==========================================================================================
' VSTO FINDER - Recursive search using FileSystemObject
' ==========================================================================================

Function FindVstoRecursive(folderPath As String) As String
    Dim fso As Object
    Set fso = CreateObject("Scripting.FileSystemObject")
    
    If fso.FolderExists(folderPath) Then
        FindVstoRecursive = SearchForVsto(fso, fso.GetFolder(folderPath))
    End If
    
    Set fso = Nothing
End Function

Private Function SearchForVsto(fso As Object, folder As Object) As String
    Dim file As Object
    Dim subFolder As Object
    
    For Each file In folder.Files
        If LCase(fso.GetExtensionName(file.Name)) = "vsto" Then
            SearchForVsto = file.Path
            Exit Function
        End If
    Next
    
    For Each subFolder In folder.SubFolders
        SearchForVsto = SearchForVsto(fso, subFolder)
        If SearchForVsto <> "" Then Exit Function
    Next
End Function


' ==========================================================================================
' VERSION MANAGEMENT - Local version tracking
' ==========================================================================================

Function GetVersionFilePath() As String
    Dim basePath As String
    basePath = Environ$("LOCALAPPDATA")
    If basePath = "" Then basePath = Environ$("Temp")
    
    Dim appFolder As String
    appFolder = basePath & "\MBI_Addin\"
    CreateFolderIfNeeded appFolder
    
    GetVersionFilePath = appFolder & "installed_version.txt"
End Function

Function GetLocalVersion() As String
    On Error Resume Next
    Dim filePath As String
    filePath = GetVersionFilePath()
    
    If Dir(filePath) = "" Then
        GetLocalVersion = ""
        Exit Function
    End If
    
    Dim fileNum As Integer
    fileNum = FreeFile
    Open filePath For Input As #fileNum
    Line Input #fileNum, GetLocalVersion
    Close #fileNum
    
    GetLocalVersion = Trim(GetLocalVersion)
    On Error GoTo 0
End Function

Sub SaveLocalVersion(version As String)
    On Error Resume Next
    Dim filePath As String
    filePath = GetVersionFilePath()
    
    Dim fileNum As Integer
    fileNum = FreeFile
    Open filePath For Output As #fileNum
    Print #fileNum, version
    Close #fileNum
    On Error GoTo 0
End Sub


' ==========================================================================================
' JSON PARSER - RegExp-based
' ==========================================================================================

Function ParseJsonValue(json As String, key As String) As String
    On Error Resume Next
    
    Dim regex As Object
    Set regex = CreateObject("VBScript.RegExp")
    regex.Global = False
    regex.IgnoreCase = True
    
    regex.Pattern = """" & EscapeRegExp(key) & """\s*:\s*""?([^"",}\s]+)""?"
    
    Dim matches As Object
    Set matches = regex.Execute(json)
    
    If matches.Count > 0 Then
        ParseJsonValue = matches(0).SubMatches(0)
        ParseJsonValue = Replace(ParseJsonValue, "\/", "/")
    Else
        ParseJsonValue = ""
    End If
    
    Set regex = Nothing
    On Error GoTo 0
End Function

Private Function EscapeRegExp(text As String) As String
    Dim regex As Object
    Set regex = CreateObject("VBScript.RegExp")
    regex.Global = True
    regex.Pattern = "([\.\*\+\?\^\$\{\}\(\)\|\[\]\\])"
    EscapeRegExp = regex.Replace(text, "\$1")
    Set regex = Nothing
End Function


' ==========================================================================================
' UI HELPERS
' ==========================================================================================

Sub UpdateStatus(message As String)
    Application.StatusBar = APP_NAME & ": " & message
    DoEvents
End Sub

Sub ClearStatusBar()
    Application.StatusBar = False
End Sub


' ==========================================================================================
' LOGGING
' ==========================================================================================

Sub WriteLog(folderPath As String, message As String)
    On Error Resume Next
    
    Dim logDir As String
    logDir = Environ$("LOCALAPPDATA") & "\MBI_Addin\"
    CreateFolderIfNeeded logDir
    
    Dim logPath As String
    logPath = logDir & "update_log.txt"
    
    Dim fileNum As Integer
    fileNum = FreeFile
    Open logPath For Append As #fileNum
    Print #fileNum, Format(Now, "yyyy-mm-dd hh:nn:ss") & " | " & message
    Close #fileNum
    
    On Error GoTo 0
End Sub


' ==========================================================================================
' FILE SYSTEM HELPERS
' ==========================================================================================

Sub CreateFolderIfNeeded(folderPath As String)
    On Error Resume Next
    Dim fso As Object
    Set fso = CreateObject("Scripting.FileSystemObject")
    
    If Not fso.FolderExists(folderPath) Then
        fso.CreateFolder folderPath
    End If
    
    Set fso = Nothing
    On Error GoTo 0
End Sub

Sub CleanupFolder(folderPath As String)
    On Error Resume Next
    Dim fso As Object
    Set fso = CreateObject("Scripting.FileSystemObject")
    
    If fso.FolderExists(folderPath) Then
        fso.DeleteFolder folderPath, True
    End If
    
    Set fso = Nothing
    On Error GoTo 0
End Sub