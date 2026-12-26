// Minimal HLSL compiler front end: hlslc <in.hlsl> <entry> <profile> <out.dxbc>. Runs under Wine.
typedef void* H; typedef unsigned int U; typedef unsigned long long Z;
__declspec(dllimport) H CreateFileA(const char*,U,U,void*,U,U,H);
__declspec(dllimport) int ReadFile(H,void*,U,U*,void*);
__declspec(dllimport) int WriteFile(H,const void*,U,U*,void*);
__declspec(dllimport) U GetFileSize(H,U*);
__declspec(dllimport) int CloseHandle(H);
__declspec(dllimport) char* GetCommandLineA(void);
__declspec(dllimport) void* VirtualAlloc(void*,Z,U,U);
__declspec(dllimport) void ExitProcess(U);
__declspec(dllimport) H GetStdHandle(U);
typedef struct Blob Blob; struct Blob{struct{long(*qi)(Blob*,void*,void**);U(*ar)(Blob*);U(*rel)(Blob*);void*(*ptr)(Blob*);Z(*size)(Blob*);}*v;};
__declspec(dllimport) long D3DCompile(const void*,Z,const char*,const void*,void*,const char*,const char*,U,U,Blob**,Blob**);
int _fltused=0;
void mainCRTStartup(void){
  char*c=GetCommandLineA();char*a[8];int n=0;
  while(*c&&n<8){while(*c==' ')c++;if(!*c)break;char q=0;if(*c=='"'){q=1;c++;}a[n++]=c;while(*c&&(q?*c!='"':*c!=' '))c++;if(*c)*c++=0;}
  U w;H e=GetStdHandle((U)-12);
  if(n<5)ExitProcess(2);
  H f=CreateFileA(a[1],0x80000000u,1,0,3,0,0);if(f==(H)-1)ExitProcess(3);
  U s=GetFileSize(f,0);char*b=VirtualAlloc(0,s+1,0x3000,4);ReadFile(f,b,s,&w,0);CloseHandle(f);
  Blob*o=0,*r=0;long h=D3DCompile(b,s,a[1],0,0,a[2],a[3],(1<<15),0,&o,&r);
  if(r)WriteFile(e,r->v->ptr(r),(U)r->v->size(r),&w,0);
  if(h<0||!o)ExitProcess(1);
  f=CreateFileA(a[4],0x40000000u,0,0,2,0,0);WriteFile(f,o->v->ptr(o),(U)o->v->size(o),&w,0);CloseHandle(f);ExitProcess(0);
}
