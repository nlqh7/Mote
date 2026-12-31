// Local x64 Node-API kernel. Only the five stable C functions used here are imported.
// Both buffers stay owned by the JS caller. Use double intermediates just like JS.
#include <stdint.h>
#include <stddef.h>
typedef void *env_t, *value_t, *info_t;
typedef value_t (*callback_t)(env_t,info_t);
extern int napi_get_cb_info(env_t,info_t,size_t*,value_t*,value_t*,void**);
extern int napi_get_typedarray_info(env_t,value_t,int*,size_t*,void**,value_t*,size_t*);
extern int napi_get_value_int32(env_t,value_t,int32_t*);
extern int napi_create_function(env_t,const char*,size_t,callback_t,void*,value_t*);
extern int napi_throw_type_error(env_t,const char*,const char*);
static void round_field(float *restrict f,float *restrict b,int n,int w,int passes){
  for(int j=0;j<passes;j++){
    for(int i=w;i<n-w;i++)b[i]=((double)f[i-1]+2.0*f[i]+f[i+1])*.25;
    for(int i=w*2;i<n-w*2;i++)f[i]=((double)b[i-w]+2.0*b[i]+b[i+w])*.25;
  }
}
static value_t run(env_t e, info_t cb){
  size_t argc=4,n,m;
  int type,w,passes;
  value_t a[4];
  void *f,*b;
  if(napi_get_cb_info(e,cb,&argc,a,NULL,NULL)||argc!=4||
     napi_get_typedarray_info(e,a[0],&type,&n,&f,NULL,NULL)||type!=7||
     napi_get_typedarray_info(e,a[1],&type,&m,&b,NULL,NULL)||type!=7||
     napi_get_value_int32(e,a[2],&w)||napi_get_value_int32(e,a[3],&passes)||
     !f||!b||n!=m||n>1048576||w<2||w>4096||n<5u*w||passes<1||passes>32||
     ((uintptr_t)f<(uintptr_t)b+n*4&&(uintptr_t)b<(uintptr_t)f+n*4)){
    napi_throw_type_error(e,NULL,"invalid float field");return NULL;
  }
  round_field(f,b,(int)n,w,passes);
  return a[0];
}
__declspec(dllexport) value_t napi_register_module_v1(env_t e,value_t exports){
 value_t fn;return napi_create_function(e,"roundField",10,run,NULL,&fn)?NULL:fn;
}