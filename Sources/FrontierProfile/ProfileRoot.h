// SPDX-License-Identifier: GPL-3.0-or-later
// Frontier profile, 2026-12-27. Derived from the local Viewer path check.
// The language-neutral Win32 paths are checked before the original ANSI code is used.
#pragma once
#include <windows.h>
#include <string>

namespace ViewerPath {
    inline bool ordinaryDirectory(const std::wstring& folder) {
        DWORD flags = GetFileAttributesW(folder.c_str());
        return flags != INVALID_FILE_ATTRIBUTES && (flags & FILE_ATTRIBUTE_DIRECTORY)
            && !(flags & FILE_ATTRIBUTE_REPARSE_POINT);
    }

    inline bool validMarker(const std::wstring& file) {
        HANDLE h = CreateFileW(file.c_str(), GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING,
                               FILE_FLAG_OPEN_REPARSE_POINT, NULL);
        if(h == INVALID_HANDLE_VALUE) return false;
        static const char expected[] = "frontier-classic-035-v1";
        char got[sizeof(expected)] = {};
        DWORD length = 0;
        BY_HANDLE_FILE_INFORMATION info = {};
        const bool ok = GetFileInformationByHandle(h,&info)
            && !(info.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT))
            && info.nFileSizeHigh == 0 && info.nFileSizeLow == sizeof(expected)-1
            && ReadFile(h,got,sizeof(got),&length,NULL)
            && length == sizeof(expected)-1 && !memcmp(got,expected,sizeof(expected)-1);
        CloseHandle(h);
        return ok;
    }

    inline bool resolve(std::string& root) {
        wchar_t exe[MAX_PATH], current[MAX_PATH];
        DWORD n = GetModuleFileNameW(NULL,exe,MAX_PATH);
        DWORD m = GetCurrentDirectoryW(MAX_PATH,current);
        if(!n || n >= MAX_PATH || !m || m >= MAX_PATH) return false;
        const std::wstring path(exe,n);
        size_t sep = path.find_last_of(L'\\');
        if(sep == std::wstring::npos || sep > 117 || sep < 4 ||
           _wcsicmp(path.c_str()+sep+1,L"kenshi_x64.exe") != 0) return false;
        const std::wstring folder = path.substr(0,sep);
        if(!((folder[0] >= L'A' && folder[0] <= L'Z') || (folder[0] >= L'a' && folder[0] <= L'z')) ||
           folder.compare(1,2,L":\\") != 0 ||
           folder.substr(folder.find_last_of(L'\\')+1) != L"Classic035" ||
           _wcsicmp(current,folder.c_str()) != 0) return false;
        for(size_t i=0;i<folder.size();++i)
            if(folder[i] < 32 || folder[i] > 126 || current[i] < 32 || current[i] > 126) return false;
        for(size_t end=folder.find(L'\\',3);end!=std::wstring::npos;end=folder.find(L'\\',end+1))
            if(!ordinaryDirectory(folder.substr(0,end))) return false;
        if(!ordinaryDirectory(folder) || !validMarker(folder+L"\\.frontier-classic")) return false;
        root.assign(folder.begin(),folder.end());
        return true;
    }
}