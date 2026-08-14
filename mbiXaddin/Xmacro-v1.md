Option Explicit

' ==========================================================================================
' MBI Add-in Installer - English Version (StatusBar Only)
' ==========================================================================================

#If VBA7 Then
    Private Declare PtrSafe Function ShellExecute Lib "shell32.dll" Alias "ShellExecuteA" _
        (ByVal hwnd As LongPtr, ByVal lpOperation As String, ByVal lpFile As String, _
         ByVal lpParameters As String, ByVal lpDirectory As String, ByVal nShowCmd As Long) As LongPtr
#Else
    Private Declare Function ShellExecute Lib "shell32.dll" Alias "ShellExecuteA" _
        (ByVal hwnd As Long, ByVal lpOperation As String, ByVal lpFile As String, _
         ByVal lpParameters As String, ByVal lpDirectory As String, ByVal nShowCmd As Long) As Long
#End If

Sub StartMBIUpdate()
    On Error GoTo ErrorHandler
    
    Dim downloadUrl As String, savePath As String, folderPath As String
    Dim jsonResponse As String, vstoPath As String
    Dim http As Object
    
    ' 1. Directory Configuration
    folderPath = Environ$("Temp") & "\MBI_Addin_Update\"
    If Dir(folderPath, vbDirectory) = "" Then MkDir folderPath
    savePath = folderPath & "package.zip"
    
    ' Clear previous status
    Application.StatusBar = "MBI Add-in: Initializing..."
    DoEvents
    
    ' 2. Establish Connection & Check Version
    Application.StatusBar = "MBI Add-in: Connecting to server..."
    Set http = CreateObject("MSXML2.ServerXMLHTTP.6.0")
    
    http.Open "GET", "https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/refs/heads/main/Xadd-in/json/version.json", False
    http.Send
    
    If http.Status <> 200 Then
        Application.StatusBar = "MBI Add-in: Connection failed (Code: " & http.Status & ")"
        GoTo ExitPoint
    End If
    
    jsonResponse = http.ResponseText
    downloadUrl = ParseJsonSimple(jsonResponse, "url")
    
    If downloadUrl = "" Then
        Application.StatusBar = "MBI Add-in: Error - Could not find download URL."
        GoTo ExitPoint
    End If
    
    ' 3. Download Package
    Application.StatusBar = "MBI Add-in: Update found. Downloading..."
    http.Open "GET", downloadUrl, False
    http.Send
    
    If http.Status = 200 Then
        ' Write Binary Data
        Dim fileNum As Integer
        Dim fileBytes() As Byte
        fileBytes = http.ResponseBody
        
        fileNum = FreeFile
        Open savePath For Binary Access Write As #fileNum
        Put #fileNum, 1, fileBytes
        Close #fileNum
    Else
        Application.StatusBar = "MBI Add-in: Download failed."
        GoTo ExitPoint
    End If
    
    ' 4. Extraction
    Application.StatusBar = "MBI Add-in: Download complete. Extracting files..."
    Dim shellApp As Object
    Set shellApp = CreateObject("Shell.Application")
    shellApp.Namespace(CVar(folderPath)).CopyHere shellApp.Namespace(CVar(savePath)).Items, 16 + 4
    
    ' 5. Locate & Execute .vsto
    vstoPath = FindVstoFile(folderPath)
    
    If vstoPath <> "" Then
        Application.StatusBar = "MBI Add-in: Launching installer..."
        ShellExecute 0, "open", vstoPath, "", "", 1
        ' Final clear after short delay
        Application.OnTime Now + TimeValue("00:00:05"), "ClearStatusBar"
    Else
        Application.StatusBar = "MBI Add-in: Error - .vsto file not found in package."
    End If
    
ExitPoint:
    Set http = Nothing
    Exit Sub

ErrorHandler:
    Application.StatusBar = "MBI Add-in Error: " & Err.Description
    Resume ExitPoint
End Sub

' Helper to clear the status bar
Sub ClearStatusBar()
    Application.StatusBar = False
End Sub

' Simple JSON Parser
Function ParseJsonSimple(json As String, key As String) As String
    Dim p1 As Long, p2 As Long, p3 As Long
    p1 = InStr(1, json, """" & key & """")
    If p1 > 0 Then
        p2 = InStr(p1 + Len(key) + 2, json, """")
        p3 = InStr(p2 + 1, json, """")
        ParseJsonSimple = Mid(json, p2 + 1, p3 - p2 - 1)
        ParseJsonSimple = Replace(ParseJsonSimple, "\/", "/")
    End If
End Function

' Recursive VSTO Finder
Function FindVstoFile(path As String) As String
    Dim fileName As String
    fileName = Dir(path & "*.vsto")
    If fileName <> "" Then
        FindVstoFile = path & fileName
    Else
        Dim subFolder As String
        subFolder = Dir(path, vbDirectory)
        Do While subFolder <> ""
            If subFolder <> "." And subFolder <> ".." Then
                If (GetAttr(path & subFolder) And vbDirectory) = vbDirectory Then
                    fileName = Dir(path & subFolder & "\*.vsto")
                    If fileName <> "" Then
                        FindVstoFile = path & subFolder & "\" & fileName
                        Exit Function
                    End If
                End If
            End If
            subFolder = Dir
        Loop
    End If
End Function

