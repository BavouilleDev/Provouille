/* Linux x86-64 ABI harness; the production binary itself is not executed by Premiere here. */
#define _GNU_SOURCE
#include <assert.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <sys/mman.h>
#include <stdlib.h>

#define MS __attribute__((ms_abi))
#define U8 uint8_t
#define W 129
#define H 97
#define STEP 7
#define SAMPLES 1021

static uint16_t u16(const U8 *p){ uint16_t x; memcpy(&x,p,2); return x; }
static uint32_t u32(const U8 *p){ uint32_t x; memcpy(&x,p,4); return x; }
static uint64_t u64(const U8 *p){ uint64_t x; memcpy(&x,p,8); return x; }
static void set32(U8 *p,uint32_t x){ memcpy(p,&x,4); }
static void set64(U8 *p,uint64_t x){ memcpy(p,&x,8); }

typedef int (MS *effect)(int,U8*,U8*,U8**,U8*,void*);
static U8 inputs[SAMPLES][W*H*4];
static U8 output[W*H*4];
static U8 input[512], outdata[256], param[7][0x238], world[100];
static const char *names[]={"Grid Size","Time Offset (frames)","Randomize","Seed","Spacing (px)","Border Color"};
static int added, checkout_n, checkin_n, abort_n;

static effect load(const char *source){
 FILE *f=fopen(source,"rb"); assert(f); U8 file[6144]; assert(fread(file,1,sizeof file,f)==sizeof file); assert(fgetc(f)==EOF); fclose(f);
 uint32_t p=u32(file+0x3c); assert(!memcmp(file+p,"PE\0\0",4)); assert(u16(file+p+4)==0x8664);
 const U8 *op=file+p+24; assert(u16(op)==0x20b);
 uint32_t imagesz=u32(op+56), rva=u32(op+112+5*8), relsize=u32(op+112+5*8+4);
 U8 *image=mmap(NULL,imagesz,PROT_READ|PROT_WRITE,MAP_PRIVATE|MAP_ANONYMOUS,-1,0); assert(image!=MAP_FAILED);
 const U8 *sec=op+u16(file+p+20);
 for(int i=0;i<u16(file+p+6);++i,sec+=40){
  uint32_t v=u32(sec+12), n=u32(sec+16), from=u32(sec+20);
  assert(v+n<=imagesz&&from+n<=sizeof file);
  memcpy(image+v,file+from,n);
 }
 uint64_t delta=(uintptr_t)image-u64(op+24);
 for (U8 *b=image+rva; b<image+rva+relsize; b+=u32(b+4)){
  uint32_t page=u32(b), size=u32(b+4); assert(size>=8 && page<imagesz);
  for(unsigned j=8;j<size;j+=2){
    unsigned x=u16(b+j); if(!x)continue; assert((x>>12)==10);
    U8 *target=image+page+(x&0xfff); set64(target,u64(target)+delta);
  }
 }
 assert(!mprotect(image+0x1000,0x1000,PROT_READ|PROT_EXEC));
 const U8 *exports=image+u32(op+112);
 assert(u32(exports+20)==1 && u32(exports+24)==1);
 assert(!strcmp((char *)image+u32(image+u32(exports+32)),"EffectMain"));
 return (effect)(image+u32(image+u32(exports+28)));
}

static void layer(U8 *data,U8 *pixels){set64(data+0x18,(uintptr_t)pixels);set32(data+0x20,W*4);set32(data+0x24,W);set32(data+0x28,H);}
static MS int add(void *ref,int index,U8 *def){
 assert(ref==(void*)0x1234 && index==-1);
 assert(added<6 && u32(def)==(unsigned)(added+1));
 assert(!strcmp((char *)def+0x10,names[added]));
 added++;
 return 0;
}
static MS int checkout(void *ref,int index,int time,int step,int scale,U8 *def){
 assert(ref==(void*)0x1234 && index==0 && step==STEP && scale==1234);
 assert(time>=0 && time%STEP==0 && time/STEP<SAMPLES);
 layer(def+0x38,inputs[time/STEP]); checkout_n++; return 0;
}
static MS int checkin(void *ref,U8 *def){
 assert(ref==(void*)0x1234 && u64(def+0x50)); checkin_n++; return 0;
}
static MS int should_abort(void *ref){assert(ref==(void*)0x1234);abort_n++;return 0;}

static void setup(effect f){
 memset(input,0,sizeof input); memset(outdata,0,sizeof outdata); added=0;
 set64(input+0xb8,0x1234);
 set64(input+0x10,(uintptr_t)add);
 assert(!f(1,input,outdata,NULL,NULL,NULL)); assert(u32(outdata)==0x80201 && u32(outdata+0x60)==6);
 assert(!f(4,input,outdata,NULL,NULL,NULL)); assert(added==6 && u32(outdata+0x30)==7);
 set64(input,(uintptr_t)checkout);set64(input+8,(uintptr_t)checkin);set64(input+0x18,(uintptr_t)should_abort);
 set32(input+0xe4,STEP);set32(input+0xe8,SAMPLES*STEP);set32(input+0xf0,1234);
}

static uint32_t color(int sample){return 0x230000ffu|(uint32_t)sample<<8;}
static uint64_t render(effect f,int grid,int offset,int shuffle,int seed,int spacing,int current){
 U8 *pp[7]; for(int i=0;i<7;i++)pp[i]=param[i];
 memset(param,0,sizeof param); memset(output,0,sizeof output);
 layer(param[0]+0x38,inputs[current]);
 layer(world,output);
 set32(input+0xe0,current*STEP);set32(param[1]+0x38,grid);set32(param[2]+0x38,offset);
 set32(param[3]+0x38,shuffle);set32(param[4]+0x38,seed);set32(param[5]+0x38,spacing);
 set32(param[6]+0x38,0xed73a3ff);
 checkout_n=checkin_n=abort_n=0;
 assert(!f(11,input,outdata,pp,world,NULL));
 assert(abort_n==grid*grid && checkout_n==checkin_n);
 assert(checkout_n==(offset==0?0:grid*grid-1));
 int seen[SAMPLES]={0};
 for(int y=0;y<grid;y++) for(int x=0;x<grid;x++){
  int cx=((x*W/grid)+((x+1)*W/grid))/2;
  int cy=((y*H/grid)+((y+1)*H/grid))/2;
  uint32_t v=u32(output+(cy*W+cx)*4);
  int frame=(v>>8)&0xffff;
  assert(frame<SAMPLES && v==color(frame));
  if(!offset)assert(frame==current);
  else{
   int ordered=(current+(y*grid+x)*offset)%SAMPLES;if(ordered<0)ordered+=SAMPLES;
   if(!shuffle)assert(frame==ordered);
   assert(!seen[frame]++);
  }
 }
 if(spacing && grid>1) assert(u32(output+((H/4)*W+W/grid)*4)==0xed73a3ff);
 uint64_t sig=0xcbf29ce484222325ULL;
 for(size_t i=0;i<sizeof output;i++){assert(output[i]||i%4);sig=(sig^output[i])*0x100000001b3ULL;}
 return sig;
}

int main(int argc,char **argv){
 assert(argc==3);
 for(int n=0;n<SAMPLES;n++)for(int i=0;i<W*H;i++)set32(inputs[n]+i*4,color(n));
 effect old=load(argv[1]), fresh=load(argv[2]);
 int cases[][6]={{1,4,0,1,0,5},{2,4,0,1,0,1009},{4,60,0,1,0,12},{4,60,1,1,0,20},{4,60,1,7,0,20},{4,-60,1,7,0,30},{4,4,0,1,4,20},{16,4,1,7,0,20},{4,0,1,7,0,20}};
 uint64_t signatures[sizeof cases/sizeof cases[0]];
 for(unsigned i=0;i<sizeof cases/sizeof cases[0];i++){
  int *a=cases[i]; setup(old); uint64_t x=render(old,a[0],a[1],a[2],a[3],a[4],a[5]);
  setup(fresh); uint64_t y=render(fresh,a[0],a[1],a[2],a[3],a[4],a[5]);
  assert(x==y); signatures[i]=y;
  printf("%d x %d, step %+d, shuffle %d seed %d spacing %d -> %016llx, %d checkout/checkins\n",a[0],a[0],a[1],a[2],a[3],a[4],(unsigned long long)y,checkout_n);
 }
 assert(signatures[3]!=signatures[4]);
 puts("EffectMain setup and pixel-exact parity PASS; test uses emulated host callbacks, not Premiere.");
 return 0;
}
