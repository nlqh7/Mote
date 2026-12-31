#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
typedef void *env_t, *value_t, *info_t;
typedef value_t (*callback_t)(env_t,info_t);
extern int napi_get_cb_info(env_t,info_t,size_t*,value_t*,value_t*,void**);
extern int napi_get_buffer_info(env_t,value_t,void**,size_t*);
extern int napi_create_function(env_t,const char*,size_t,callback_t,void*,value_t*);
extern int napi_throw_type_error(env_t,const char*,const char*);
extern int napi_add_env_cleanup_hook(env_t,void (*)(void*),void*);
#define CAP (9*1024*1024)
static uint32_t *dest;
static void cleanup(void *unused){
 if(dest)UnmapViewOfFile(dest);
 dest=NULL;
}
static value_t upload(env_t e,info_t cb){
 size_t argc=1,bytes;
 value_t source;
 void *ptr;
 if(!dest||napi_get_cb_info(e,cb,&argc,&source,NULL,NULL)||argc!=1||
    napi_get_buffer_info(e,source,&ptr,&bytes)||!ptr||!bytes||bytes>CAP||bytes%4){
  napi_throw_type_error(e,NULL,"invalid pixel source");return NULL;
 }
 const uint32_t *restrict src=ptr;
 uint32_t *restrict dst=dest;
 for(size_t i=0;i<bytes/4;i++){
  uint32_t x=src[i];
  dst[i]=(x&0xff00ff00U)|((x>>16)&255)|((x&255)<<16);
 }
 MemoryBarrier();
 return source;
}
__declspec(dllexport) value_t napi_register_module_v1(env_t e,value_t exports){
 wchar_t name[128];
 DWORD len=GetEnvironmentVariableW(L"MOTE_TILE",name,128);
 if(!len||len>=128||wcsncmp(name,L"Local\\MoteTile-",15)!=0)goto error;
 HANDLE file=OpenFileMappingW(FILE_MAP_WRITE,FALSE,name);
 if(!file)goto error;
 dest=MapViewOfFile(file,FILE_MAP_WRITE,0,0,CAP);
 CloseHandle(file);
 if(!dest||napi_add_env_cleanup_hook(e,cleanup,NULL))goto error;
 value_t fn;
 if(!napi_create_function(e,"upload",6,upload,NULL,&fn))return fn;
 error:
 cleanup(NULL);
 napi_throw_type_error(e,NULL,"shared tile unavailable");return NULL;
}