#include <windows.h>
#include <cstdio>
#include <vector>
#include <cmath>
#include "FvSDK.h"
template<class T> bool get(FvSession session,FvMetricType type,T& out){
 Samples q;q.type=type;
 FvSDK_ReadData(session,&q,1);
 if(!q.mNumSamples||q.mNumSamples>4096)return false;
 std::vector<T> buf(q.mNumSamples);
 q.mData=buf.data();if(FvSDK_ReadData(session,&q,1)!=FV_SUCCESS||!q.mNumSamples||q.mNumSamples>buf.size())return false;
 out=buf[q.mNumSamples-1];return true;
}
int main(){
 if(FvSDK_Initialize()!=FV_SUCCESS)return 1;
 FvSession s=nullptr;if(FvSDK_CreateSession(&s)!=FV_SUCCESS){FvSDK_Shutdown();return 2;}
 FvMetricType types[]={eCPUPkgTemp,eCPUFreq,eCPUPwr};
 auto e=FvSDK_EnableMetrics(s,types,3);
 auto r=FvSDK_StartSession(s);
 if(e==FV_SUCCESS&&(r==FV_SUCCESS||r==FV_SDK_SESSION_IN_PROGRESS)){
  char line[32];
  while(fgets(line,sizeof(line),stdin)){
   if(line[0]!='s')break;
   if(FvSDK_SampleData(s,FVSDK_SAMPLEDATA_DONOTWAIT)==FV_SUCCESS){
    CPUPkgTemp t;CPUFreq f;CPUPwr p;
    double temp=get(s,eCPUPkgTemp,t)?t.mCPUPkgTemp:-1;
    double freq=get(s,eCPUFreq,f)?(double)f.mCPUFreq:-1;
    double power=get(s,eCPUPwr,p)?p.mPkgPwr:-1;
    printf("%.3f,%.3f,%.3f\n",temp,freq,power);
   }else puts("-1,-1,-1");
   fflush(stdout);
  }
 }
 FvSDK_StopSession(s);FvSDK_DestroySession(s);FvSDK_Shutdown();return 0;
}
