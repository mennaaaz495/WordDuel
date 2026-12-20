// Private binary stdin: float sample count, then mono 16 kHz floats. No audio files.
#include <onnxruntime_cxx_api.h>
#include <iostream>
#include <cmath>
#include <algorithm>
#include <fcntl.h>
#include <io.h>
#include "phones.h"

void encode(Ort::Session &model,Ort::MemoryInfo &mem,const std::vector<float> &raw,int a,int b,float peak) {
    if(b-a>47500){std::cout<<"?"<<std::endl;return;}
    std::vector<float> x(51200);
    for(int j=a;j<b;j++)x[1600+j-a]=raw[j]*.7f/peak;
    int64_t dims[]={1,1,51200};
    auto t=Ort::Value::CreateTensor<float>(mem,x.data(),x.size(),dims,3);
    const char *in[]={"wave"}, *out[]={"/layers.2/Add_1_output_0"};
    auto result=model.Run(Ort::RunOptions{nullptr},in,&t,1,out,1);
    auto p=result[0].GetTensorData<float>();
    int frames=std::max(5,(b-a+319)/320);
    // Preserve coarse time order, allowing overlap between adjacent segments.
    for(int bin=0;bin<5;bin++){
        int start=std::max(0,frames*bin/5-2),end=std::min(frames,frames*(bin+1)/5+2);
        for(int j=0;j<384;j++){
            float sum=0;
            for(int k=start;k<end;k++)sum+=p[(5+k)*384+j];
            std::cout<<sum/(end-start)<<" ";
        }
    }
    std::cout<<std::endl;
}
int main() try {
    _setmode(_fileno(stdin),_O_BINARY);
    Ort::Env env(ORT_LOGGING_LEVEL_ERROR,"WordDuel");
    env.DisableTelemetryEvents();
    Ort::SessionOptions options;
    options.SetIntraOpNumThreads(3);
    options.SetGraphOptimizationLevel(GraphOptimizationLevel::ORT_ENABLE_ALL);
    Ort::Session session(nullptr),multi(nullptr);
    auto mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
    const char *inputs[]={"audio"}, *outputs[]={"logits"};
    int n;
    while(std::cin.read((char*)&n,4)){
        bool multilingual=n<0; if(multilingual)n=-n;
        if(n<1600 || n>192000)return 2;
        std::vector<float> raw(n);
        if(!std::cin.read((char*)raw.data(),4*n))return 3;
        float peak=0;
        for(float v:raw)peak=std::max(peak,std::abs(v));
        int a=0,b=n;
        while(a<b && std::abs(raw[a])<peak*.035f)a++;
        while(b>a && std::abs(raw[b-1])<peak*.035f)b--;
        if(peak<.006f || b-a<700 || b-a>64000){std::cout<<"?"<<std::endl;continue;}
        a=std::max(0,a-960); b=std::min(n,b+1280);
        if(multilingual){
            if(!multi)multi=Ort::Session(env,L"multilingual.onnx",options);
            encode(multi,mem,raw,a,b,peak);continue;
        }
        if(!session)session=Ort::Session(env,L"model.int8.onnx",options);
        std::vector<float> x(b-a+1600,0);
        std::copy(raw.begin()+a,raw.begin()+b,x.begin()+800);
        double sum=0,squares=0;
        for(float v:x){sum+=v;squares+=v*v;}
        double mean=sum/x.size(),sd=std::sqrt(squares/x.size()-mean*mean+1e-7);
        for(float& v:x)v=float((v-mean)/sd);
        int64_t dims[]={1,(int64_t)x.size()};
        auto t=Ort::Value::CreateTensor<float>(mem,x.data(),x.size(),dims,2);
        auto out=session.Run(Ort::RunOptions{nullptr},inputs,&t,1,outputs,1);
        auto shape=out[0].GetTensorTypeAndShapeInfo().GetShape();
        if(shape.size()!=3 || shape[2]!=127)return 4;
        auto p=out[0].GetTensorData<float>();
        int last=-1;
        for(int f=0;f<shape[1];++f,p+=127){
            int token=int(std::max_element(p,p+127)-p);
            if(token!=last && *phones[token])std::cout<<phones[token]<<" ";
            last=token;
        }
        std::cout<<std::endl;
    }
    return 0;
} catch(const std::exception& e){ std::cerr<<e.what();return 1; }

