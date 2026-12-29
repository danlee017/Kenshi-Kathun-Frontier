// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include <windows.h>
#include <wincrypt.h>
#include <bcrypt.h>
#include <string>
#include <fstream>
#include "Issuer.h"
#pragma comment(lib,"bcrypt.lib")
#pragma comment(lib,"advapi32.lib")

namespace SignedProfile {
inline std::string hex(const BYTE* data) {
    std::string s;
    const char* digits="0123456789abcdef";
    for(unsigned i=0;i<32;++i) {
        s+=digits[data[i]>>4]; s+=digits[data[i]&15];
    }
    return s;
}
inline DWORD number(const BYTE* data) {
    DWORD n;
    memcpy(&n,data,sizeof(n));
    return n;
}
inline bool authentic(BYTE* data) {
    HCRYPTPROV provider=0;
    HCRYPTHASH hash=0;
    BCRYPT_ALG_HANDLE alg=NULL;
    BCRYPT_KEY_HANDLE pub=NULL;
    BYTE digest[32];
    DWORD size=sizeof(digest);
    bool ok=CryptAcquireContextA(&provider,NULL,NULL,PROV_RSA_AES,CRYPT_VERIFYCONTEXT)
        && CryptCreateHash(provider,CALG_SHA_256,0,0,&hash)
        && CryptHashData(hash,data,200,0)
        && CryptGetHashParam(hash,HP_HASHVAL,digest,&size,0) && size==32
        && BCryptOpenAlgorithmProvider(&alg,BCRYPT_ECDSA_P256_ALGORITHM,NULL,0)==0
        && BCryptImportKeyPair(alg,NULL,BCRYPT_ECCPUBLIC_BLOB,&pub,issuerBlob,sizeof(issuerBlob),0)==0
        && BCryptVerifySignature(pub,NULL,digest,size,data+200,64,0)==0;
    if(pub) BCryptDestroyKey(pub);
    if(alg) BCryptCloseAlgorithmProvider(alg,0);
    if(hash) CryptDestroyHash(hash);
    if(provider) CryptReleaseContext(provider,0);
    return ok;
}
struct Pins { std::string kathun,reworked,editor,merged; };
inline bool load(const std::string& path,Pins& out) {
    BYTE data[264];
    std::ifstream f(path.c_str(),std::ios::binary);
    if(!f.read((char*)data,sizeof(data)) || f.peek()!=EOF || f.bad() || !authentic(data)) return false;
    if(memcmp(data,"KFR13.01",8)!=0 || !number(data+8)
        || !(number(data+12)|number(data+16)) || !(number(data+20)|number(data+24))
        || hex(data+28)!="f94b53153a469d6345ac4f5ffac2d14c8f8a82966fee4c1bdaca68a28343b54f"
        || !number(data+60) || number(data+60)>(10u<<20)
        || !number(data+96) || number(data+96)>(10u<<20)
        || !number(data+132) || number(data+132)>(1u<<20)) return false;
    out.kathun=hex(data+64); out.reworked=hex(data+100);
    out.editor=hex(data+136); out.merged=hex(data+168);
    return true;
}
}
