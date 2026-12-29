// SPDX-License-Identifier: GPL-3.0-or-later
// Frontier Client, 2026-12-29. Standalone OGRE profile plugin, built against KenshiLib.
// Reuses the local Viewer's mod selection and save directory checks.
// No RE sources or game binaries are linked here. RE owns both KEP entry points.
// Init is an internal, version-specific host API. Needed before RE initializes
// the same 0.5.0 instance. Never override a version or use a different build.
#define KENSHILIB_INTERNAL
#include <kenshi/Kenshi.h>
#undef KENSHILIB_INTERNAL
#include <kenshi/GameWorld.h>
#include <kenshi/ModInfo.h>
#include <kenshi/Globals.h>
#include <kenshi/SaveManager.h>
#include <kenshi/PlayerInterface.h>
#include <kenshi/gui/SplashScreen.h>
#include <core/Functions.h>
#include <fstream>
#include <typeinfo>
#include <algorithm>
#include <vector>
#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <wincrypt.h>
#include <ogre/OgreWindowEventUtilities.h>
#include "ProfileRoot.h"
#include "SignedProfile.h"
#pragma comment(lib, "advapi32.lib")

namespace {
std::string root, kep;
const char* names[] = {"KenshiExtensionPlugin", "UnknownRegionsAdventures", "ComDroid", "RecruitPrisonersSW", "LocalTurretNormal"};
const unsigned total = sizeof(names)/sizeof(*names);
const char* hashes[] = {
    "d7b28d02ab4f5c24b3a701c74c35cc2bad5bcf367549ffd4cbdf31934fb4d208",
    "b40a00f00f69d9a0a28cff2dc30ad51ea5b052b70ef41de9bc29b46932f624fc",
    "ff01d50a9054a31eedb66561efc6e52f4ecc423a0f74e23395e82e89c5eccb3a",
    "7f7ce157273eed6868d06babbc4dab761df11cc0ddaac4b6c2b7744701080a51",
    "f7812959ab6288ac97e76dda8f6163c30e03cd91ce1e85f217623f8ae007bb39"
};
GameWorld* discovering = NULL;
GameWorld* reading = NULL;
bool filtered = false, started = false, loaded = false;
const char* coreHash="324a5c2626a813c03d95a507f770f1dfc1aec62c5dde6b08cfb494e582f25a9a";
const char* pluginHash="30d4aa00c35dbf6dd621fba4abf8c34081316481b1c9c7ffe549a079d75a8d5f";

void trace(const std::string& msg) {
    std::ofstream out((root+"\\FrontierProfile.log").c_str(), std::ios::app);
    out << GetCurrentProcessId() << " " << msg << std::endl;
}
void require(bool ok, const std::string& msg) {
    if (!ok) {
        trace("REFUSED " + msg);
        ExitProcess(107);
    }
}
std::string full(const std::string& raw) {
    char buf[MAX_PATH];
    DWORD n = GetFullPathNameA(raw.c_str(), MAX_PATH, buf, NULL);
    require(n && n < MAX_PATH, "bad path");
    std::string path(buf);
    while (path.size() > 3 && path[path.size()-1] == '\\') path.resize(path.size()-1);
    return path;
}
bool same(const std::string& raw, const std::string& expected) {
    return !raw.empty() && !_stricmp(full(raw).c_str(),expected.c_str());
}
void regular(const std::string& path) {
    require(path.compare(0,root.size(),root)==0 && full(path)==path, "outside profile");
    for(size_t p=3; p!=std::string::npos;) {
        p=path.find('\\',p);
        DWORD attrs=GetFileAttributesA(path.substr(0,p).c_str());
        require(attrs!=INVALID_FILE_ATTRIBUTES && !(attrs&FILE_ATTRIBUTE_REPARSE_POINT),path);
        if (p!=std::string::npos) ++p;
    }
}
void verify(const std::string& path, const char* pin) {
    regular(path);
    std::ifstream in(path.c_str(), std::ios::binary);
    HCRYPTPROV provider=0;
    HCRYPTHASH digest=0;
    require(in.good() && CryptAcquireContextA(&provider,NULL,NULL,PROV_RSA_AES,CRYPT_VERIFYCONTEXT)
        && CryptCreateHash(provider,CALG_SHA_256,0,0,&digest),path);
    BYTE buf[8192];
    do {
        in.read((char*)buf,sizeof(buf));
        require(CryptHashData(digest,buf,(DWORD)in.gcount(),0)!=FALSE,path);
    } while(in);
    DWORD size=32;
    require(in.eof() && CryptGetHashParam(digest,HP_HASHVAL,buf,&size,0) && size==32,path);
    CryptDestroyHash(digest);
    CryptReleaseContext(provider,0);
    std::string hash;
    const char* hex="0123456789abcdef";
    for(unsigned i=0;i<size;++i) {
        hash+=hex[buf[i]>>4]; hash+=hex[buf[i]&15];
    }
    require(hash==pin,"pin " + path);
}
void module(HMODULE h,const std::string& path) {
    char buf[MAX_PATH];
    DWORD n=GetModuleFileNameA(h,buf,MAX_PATH);
    require(n && n<MAX_PATH && same(buf,path),"module "+path);
}
void checkList() {
    const std::string path=root+"\\data\\mods.cfg";
    regular(path);
    std::ifstream in(path.c_str());
    std::string line;
    for(unsigned i=0;i<total;++i)
        require(std::getline(in,line) && line==std::string(names[i])+".mod","FCS order "+line);
    require(!std::getline(in,line) && in.eof(),"unexpected FCS entry");
}
bool allowed(ModInfo* mod, unsigned i) {
    return mod && mod->name==names[i] && !mod->isWorkshop && !mod->isBaseMod
        && same(mod->path,root+"\\mods\\"+names[i])
        && same(mod->file,root+"\\mods\\"+names[i]+"\\"+names[i]+".mod");
}
void noRegistration(const std::string& dir) {
    std::string path=dir+"\\RE_Kenshi.json";
    DWORD attrs=GetFileAttributesA(path.c_str());
    DWORD error=GetLastError();
    require(attrs==INVALID_FILE_ATTRIBUTES && error==ERROR_FILE_NOT_FOUND,"unexpected or inaccessible "+path);
}
void checkRegistrations() {
    noRegistration(root+"\\data");
    for(unsigned i=2;i<total;++i) noRegistration(root+"\\mods\\"+names[i]);
    verify(root+"\\mods\\UnknownRegionsAdventures\\RE_Kenshi.json","1b57704932e53e34508960d0c62e2997260e2d91e64af018b4dfbbdf02be77b2");
    verify(kep+"RE_Kenshi.json","b0456415e8c4494b9a8f2f0f5289c63fde0c9eaa57013f09a03a8eca77a1757f");
}

// The SDK supports chained listeners. Install the list filter inside RE's
// listener and the entry check outside it. Reject an unexpected callback
// order *before* asking the game to enumerate anything.
void (*gameList)(GameWorld*);
void (*reList)(GameWorld*);
void localList(GameWorld* world) {
    require(world && world==ou && world==discovering && !filtered,"mod callback order");
    checkList();
    gameList(world);
    lektor<ModInfo*>& mods=world->availabelModsOrderedList;
    unsigned workshop=0; ModInfo* chosen[total]={0};
    for(unsigned j=0;j<mods.size();++j) {
        ModInfo* m=mods[j];
        require(m!=NULL,"empty mod info");
        if(m->isWorkshop) ++workshop;
        for(unsigned i=0;i<total;++i) if(allowed(m,i)) {
            require(!chosen[i],"ambiguous "+m->name);
            chosen[i]=m;
        }
    }
    for(unsigned i=0;i<total;++i) {
        require(chosen[i]!=NULL,std::string("missing local ")+names[i]);
        mods[i]=chosen[i];
    }
    mods.count=total;
    checkList();
    checkRegistrations();
    verify(kep+"kep-core-preload-x64.dll",coreHash);
    filtered=true;
    std::ofstream out((root+"\\FrontierProfile.log").c_str(), std::ios::app);
    out << GetCurrentProcessId() << " before RE preload: " << total << " local, "
        << workshop << " workshop excluded" << std::endl;
}
void loadedModule(const std::string& path, const char* pin, const std::string& label) {
    HMODULE h = GetModuleHandleA(path.substr(path.find_last_of('\\')+1).c_str());
    require(h!=NULL,"RE did not load "+path);
    module(h,path);
    verify(path,pin);
    // KenshiLib truncates this file at startup. Both KEP modules log
    // Installed synchronously at the end of their own startPlugin routine.
    std::ifstream log((root+"\\RE_Kenshi_log.txt").c_str());
    std::string line;
    bool installed=false;
    while(std::getline(log,line)) {
        if(line.find(" "+label+": Installed")!=std::string::npos) { installed=true; break; }
    }
    require(installed,"KEP did not confirm installation: "+label);
    trace("started "+path+" "+pin);
}
void discover(GameWorld* world) {
    require(world && !discovering,"nested mod list");
    discovering=world;
    filtered=false;
    reList(world);
    discovering=NULL;
    require(filtered,"mod filter missing");
    loadedModule(kep+"kep-core-preload-x64.dll",coreHash,"kep-core-preload-x64");
    started=true;
}
void (*paths_orig)(SaveManager*);
void localPaths(SaveManager* mgr) {
    if(!mgr->location.empty() && !same(mgr->location,root+"\\save") &&
       !same(mgr->location,root+"\\profile-extra\\save")) mgr->location=root+"\\save\\";
    mgr->localSavePath=root+"\\save\\";
    mgr->userSavePath=root+"\\profile-extra\\save\\";
}
void initPaths(SaveManager* mgr) {
    paths_orig(mgr);
    localPaths(mgr);
    trace("saves "+mgr->localSavePath+" secondary "+mgr->userSavePath);
}
typedef int (SaveManager::*ScanMethod)(const std::string&,lektor<SaveInfo>&,bool);
int (*scan_orig)(SaveManager*,const std::string&,lektor<SaveInfo>&,bool);
int scan(SaveManager* mgr,const std::string& path,lektor<SaveInfo>& saves,bool details) {
    if(!same(path,root+"\\save") && !same(path,root+"\\profile-extra\\save")) {
        trace("skipped external save location");
        return 0;
    }
    trace("scan "+path);
    return scan_orig(mgr,path,saves,details);
}
void BeforeFcs() {
    checkList();
    require(started,"missing preload");
    // Ordered list is restricted. Also check the independent name lookup
    // without deleting owning objects that other engine code could reference.
    unsigned matched=0;
    for(auto it=ou->availableModsByName.begin();it!=ou->availableModsByName.end();++it) {
        for(unsigned i=0;i<total;++i) if(it->second.name==names[i]) {
            require(allowed(&it->second,i),"non-local lookup "+it->second.name);
            ++matched;
        }
    }
    require(matched==total,"incomplete FCS map");
    trace("FCS selection verified");
}
void CheckActive() {
    const lektor<ModInfo*>& mods=ou->activeMods;
    for(unsigned j=0;j<mods.size();++j) {
        ModInfo* m=mods[j];
        require(m!=NULL,"null active");
        trace("selected "+m->name+" file="+m->file+" path="+m->path+(m->isBaseMod?" core":" mod"));
    }
    const char* baseFiles[]={"gamedata.base","Newwworld.mod","Dialogue.mod","rebirth.mod"};
    unsigned pos=0, core=0;
    for(unsigned j=0;j<mods.size();++j) {
        ModInfo* m=mods[j];
        if(m->isBaseMod) {
            require(!pos && !m->isWorkshop,"unexpected base");
            require(core<4 && (same(m->file,root+"\\data\\"+baseFiles[core])
                || (m->file==baseFiles[core] && same(m->path,root+"\\data"))),"unexpected core "+m->file);
            ++core;
            continue;
        }
        require(core==4 && pos<total && allowed(m,pos),"active "+m->name);
        trace("active "+m->name+" "+m->path);
        ++pos;
    }
    require(core==4 && pos==total,"incomplete active list");
    checkRegistrations();
    verify(kep+"plugin\\KenshiExtensionPlugin.dll",pluginHash);
}

// KenshiLib declares a bool here. RE v0.3.5 calls the original as void.
// Preserve the real result and stop on rejection before RE can start KEP.
bool (*gameData)(GameWorld*);
void (*reData)(GameWorld*);
bool readData(GameWorld* world) {
    require(world && world==ou && world==reading && !loaded,"data callback order");
    BeforeFcs();
    loaded=gameData(world);
    require(loaded,"Kenshi rejected FCS selection");
    CheckActive();
    SaveManager* saves=SaveManager::getSingleton();
    require(saves!=NULL,"save manager");
    localPaths(saves);
    return loaded;
}
bool initialise(GameWorld* world) {
    require(world && !reading,"nested game data");
    reading=world;
    loaded=false;
    reData(world);
    reading=NULL;
    require(loaded,"game data check missing");
    loadedModule(kep+"plugin\\KenshiExtensionPlugin.dll",pluginHash,"KenshiExtensionPlugin");
    return loaded;
}

// OGRE's windowClosed is specific to the window close button. A menu
// exit can destroy the game world without a preceding windowClosed.
volatile LONG leavingWorld=0;
void (*releaseWorld)(GameWorld*);
void beginShutdown(GameWorld* world) {
    InterlockedExchange(&leavingWorld,1);
    trace("game world shutting down");
    releaseWorld(world);
}
// 0.3.5 registers a free-camera listener on the first splash update.
// OGRE can send it a late loss of focus after the game releases its player.
// Only delegate that event while the objects it needs are still available.
class ProfileFocus : public Ogre::WindowEventListener {
    Ogre::WindowEventListener* original;
    bool closed;
public:
    ProfileFocus() : original(NULL), closed(false) {}
    void bind(Ogre::WindowEventListener* listener) { original=listener; }
    virtual void windowClosed(Ogre::RenderWindow*) { closed=true; }
    virtual void windowFocusChange(Ogre::RenderWindow* window) {
        if(InterlockedCompareExchange(&leavingWorld,0,0)) { trace("focus skipped: world shutdown"); return; }
        if(closed || !window) { trace("focus skipped: window closing"); return; }
        if(!ou) { trace("focus skipped: no world"); return; }
        if(!ou->player) { trace("focus skipped: no player"); return; }
        if(!ou->player->camera || !gui) { trace("focus skipped: no camera or GUI"); return; }
        original->windowFocusChange(window);
    }
};
typedef Ogre::WindowEventUtilities WindowEvents;
typedef std::vector<Ogre::WindowEventListener*> Listeners;
ProfileFocus focus;
bool bound=false;
void (*reSplash)(SplashScreen*);
void observeSplash(SplashScreen* screen) {
    if(bound) { reSplash(screen); return; }
    require(!WindowEvents::_msWindows.empty(),"no render window");
    Ogre::RenderWindow* window=WindowEvents::_msWindows.front();
    Listeners previous;
    auto before=WindowEvents::_msListeners.equal_range(window);
    for(auto i=before.first;i!=before.second;++i) previous.push_back(i->second);
    reSplash(screen);
    // Only the new listener of this exact type from the verified RE module.
    // Never infer identity from its index or remove game listeners.
    Ogre::WindowEventListener* listener=NULL;
    auto after=WindowEvents::_msListeners.equal_range(window);
    for(auto i=after.first;i!=after.second;++i) {
        Ogre::WindowEventListener* candidate=i->second;
        if(!candidate || std::find(previous.begin(),previous.end(),candidate)!=previous.end()) continue;
        const std::type_info& info=typeid(*candidate);
        if(strcmp(info.raw_name(),".?AVWindowFocusListener@@")!=0) continue;
        HMODULE owner=NULL;
        require(GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
            reinterpret_cast<LPCSTR>(&info),&owner) && owner==GetModuleHandleA("RE_Kenshi.dll"),"focus listener identity");
        require(!listener,"duplicate RE focus listener");
        listener=candidate;
    }
    require(listener!=NULL,"RE 0.3.5 focus listener missing");
    focus.bind(listener);
    WindowEvents::removeWindowEventListener(window,listener);
    WindowEvents::addWindowEventListener(window,&focus);
    bound=true;
    trace("RE 0.3.5 focus listener guarded");
}

void validate() {
    if(!ViewerPath::resolve(root)) ExitProcess(107);
    kep=root+"\\mods\\KenshiExtensionPlugin\\";
    regular(root+"\\save");
    regular(root+"\\profile-extra\\save");
    module(NULL,root+"\\kenshi_x64.exe");
    verify(root+"\\kenshi_x64.exe","504b362cde850d56afb1cea6f5b7b0ee014d9dd7b47e188599d91c804502cd3e");
    verify(root+"\\KenshiLib.dll","5b6240622d06801dc39896e385efb834b8e1fe2fcdf86067d071ae7a04f6c83b");
    verify(root+"\\OgreMain_x64.dll","7d3888d21398647519f10a89b1f300d8606f761ad159e6021a797b1b9b3df5f6");
    verify(root+"\\RE_Kenshi.dll","58900f1678e4eef407fb19d12527fd8c1d3dbc5bc09903c088dc52a9134a04ee");
    verify(root+"\\CompressToolsLib.dll","94bc6d9444b9650dd57510d92981e0bef93d626796865ef69c119684430601f8");
    verify(root+"\\RE_Kenshi\\RVAs\\Steam_1.0.65.br","573c395997ed8d93dd837e27f89a440323089edd1ba93f68291631b448f9cbd0");
    SignedProfile::Pins pins;
    const std::string snapshot=root+"\\Frontier.fcp";
    if(GetFileAttributesA(snapshot.c_str())!=INVALID_FILE_ATTRIBUTES) {
        regular(snapshot);
        require(SignedProfile::load(snapshot,pins),"invalid Frontier.fcp");
        verify(root+"\\mods\\RecruitPrisonersSW\\editor\\editor_data_clone.xml",pins.editor.c_str());
        verify(root+"\\mods\\LocalTurretNormal\\locale\\ru_RU\\ru_RU.translation",pins.merged.c_str());
    } else {
        require(GetLastError()==ERROR_FILE_NOT_FOUND,"unreadable Frontier.fcp");
        pins.kathun=hashes[1]; pins.reworked=hashes[3];
    }
    for(unsigned i=0;i<total;++i) {
        std::string dir=root+"\\mods\\"+names[i]+"\\";
        verify(dir+names[i]+".mod",i==1?pins.kathun.c_str():i==3?pins.reworked.c_str():hashes[i]);
    }
    checkRegistrations();
    verify(kep+"kep-core-preload-x64.dll",coreHash);
    verify(kep+"plugin\\KenshiExtensionPlugin.dll",pluginHash);
    require(!GetModuleHandleA("RE_Kenshi.dll") && !GetModuleHandleA("kep-core-preload-x64.dll")
        && !GetModuleHandleA("KenshiExtensionPlugin.dll"),"unexpected preloaded module");
    module(GetModuleHandleA("KenshiLib.dll"),root+"\\KenshiLib.dll");
    checkList();
    trace("verified "+root);
}
}

extern "C" __declspec(dllexport) void dllStopPlugin() { }
extern "C" __declspec(dllexport) void dllStartPlugin() {
    validate();
    HMODULE self=NULL;
    require(GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
        reinterpret_cast<LPCWSTR>(&root),&self)!=0,"profile lifetime");
    module(self,root+"\\FrontierProfile.dll");
    KenshiLib::BinaryVersion v=KenshiLib::GetKenshiVersion();
    require(v.GetPlatform()==KenshiLib::BinaryVersion::STEAM && v.GetVersion()=="1.0.65","Steam 1.0.65");
    require(KenshiLib::Init(),"KenshiLib");
    using namespace KenshiLib;
    const intptr_t list=GetRealAddress(&GameWorld::initModsList);
    const intptr_t data=GetRealAddress(&GameWorld::initialisationGameData);
    require(AddHook(GetRealAddress(&SaveManager::initialisePaths),initPaths,&paths_orig)==SUCCESS,"save paths");
    require(AddHook(GetRealAddress(static_cast<ScanMethod>(&SaveManager::scanGames)),scan,&scan_orig)==SUCCESS,"save scan");
    require(AddHook(list,localList,&gameList)==SUCCESS,"local mods");
    require(AddHook(data,readData,&gameData)==SUCCESS,"FCS");

    // RE publishes only dllStartPlugin. Keep it loaded for the entire game
    // and use its synchronous OGRE entry point before the render system.
    const std::string path=root+"\\RE_Kenshi.dll";
    HMODULE re=LoadLibraryExA(path.c_str(),NULL,0x00000b00); // DLL directory, app, System32
    require(re!=NULL,"RE_Kenshi 0.3.5");
    module(re,path);
    typedef void (*StartPlugin)();
    StartPlugin start=reinterpret_cast<StartPlugin>(GetProcAddress(re,"dllStartPlugin"));
    require(start!=NULL,"RE OGRE entry");
    start();
    require(AddHook(list,discover,&reList)==SUCCESS,"discovery order");
    require(AddHook(data,initialise,&reData)==SUCCESS,"data order");
    require(AddHook(GetRealAddress(&SplashScreen::update),observeSplash,&reSplash)==SUCCESS,"focus listener registration");
    require(AddHook(GetRealAddress(&GameWorld::_DESTRUCTOR),beginShutdown,&releaseWorld)==SUCCESS,"world shutdown notification");
    trace("official RE_Kenshi 0.3.5 ready");
}
