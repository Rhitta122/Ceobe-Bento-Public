using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

namespace Tide;

// Optional on-device CPU path. The model, input tensor and thresholds are the
// same as for OpenCV. Use the original backend if the OS lacks these APIs.
// Interface definitions: Windows SDK, windows.ai.machinelearning.native.idl.
internal sealed class BlackCorridors : IDisposable
{
    [ComImport, Guid("c71e953f-37b4-4564-8658-d8396866db0d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IThreads { void SetIntraOpNumThreadsOverride(uint number); }
    [ComImport, Guid("5da37a26-0526-414b-91e4-2a0fa3ddba40"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpin { void SetIntraOpThreadSpinning(byte allow); }

    internal const int Batch=24, Features=3*40*160;
    internal const string ModelHash="864655B11FEF3080839A86E6EF6976364924064AFB439DE6A83CE3288809A9AA";
    internal static uint Threads=>(uint)Math.Clamp(Environment.ProcessorCount/4,1,4);
    static readonly long[] Shape={ Batch,3,40,160 };
    readonly LearningModelSession session;
    readonly LearningModelBinding binding;
    readonly float[] sample=new float[Batch*Features];

    internal BlackCorridors(string file){
        const string key="vision/corridor.onnx";
        file=ModelResources.FilePath(key,file);
        string expected=ModelResources.Digest(key,ModelHash);
        // Keep the checked model locked for reading until WinML has consumed it.
        using var input=File.OpenRead(file);
        using var sha=SHA256.Create();
        if(!Convert.ToHexString(sha.ComputeHash(input)).Equals(expected,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("连线组件版本不符。");
        using var model=LearningModel.LoadFromFilePath(file);
        (session,binding)=Open(model);
    }

    BlackCorridors(LearningModel model){
        (session,binding)=Open(model);
    }

    // Verify the actual signed payload, without creating a second, mutable file.
    // OpenCV also evaluates shorter batches, so the batch dimension must be dynamic.
    internal static bool Compatible(byte[] bytes){
        if(bytes is not {Length:>0 and <=33554432})return false;
        try{
            using var stream=new InMemoryRandomAccessStream();
            using(var writer=new DataWriter(stream)){
                writer.WriteBytes(bytes);
                if(writer.StoreAsync().AsTask().GetAwaiter().GetResult()!=bytes.Length)return false;
                writer.DetachStream();
            }
            stream.Seek(0);
            using var model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(stream));
            using var probe=new BlackCorridors(model);
            return probe.Scores(new byte[Batch*Features*sizeof(float)],Batch).Length==Batch;
        }catch(Exception ex)when(ex is not OutOfMemoryException){return false;}
    }

    static (LearningModelSession,LearningModelBinding) Open(LearningModel model){
        if(model.InputFeatures.Count!=1||model.OutputFeatures.Count!=1||
            model.InputFeatures[0] is not TensorFeatureDescriptor x||x.Name!="input"||
            x.TensorKind!=TensorKind.Float||!x.Shape.SequenceEqual(new long[]{-1,3,40,160})||
            model.OutputFeatures[0] is not TensorFeatureDescriptor y||y.Name!="logit"||
            y.TensorKind!=TensorKind.Float||!y.Shape.SequenceEqual(new long[]{-1}))
            throw new InvalidDataException("连线模型输入或输出格式不符。");
        var options=new LearningModelSessionOptions{BatchSizeOverride=Batch};
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22621)){
            var native=Marshal.GetObjectForIUnknown(((WinRT.IWinRTObject)options).NativeObject.ThisPtr);
            ((IThreads)native).SetIntraOpNumThreadsOverride(Threads);
            ((ISpin)native).SetIntraOpThreadSpinning(0);
        }
        var cpu=new LearningModelDevice(LearningModelDeviceKind.Cpu);
        var session=new LearningModelSession(model,cpu,options);
        try{return (session,new LearningModelBinding(session));}
        catch{session.Dispose();throw;}
    }

    internal float[] Scores(byte[] bytes,int count){
        if(count is <1 or >Batch||bytes.Length<count*Features*4)
            throw new InvalidDataException("连线批次大小不符。");
        System.Buffer.BlockCopy(bytes,0,sample,0,count*Features*4);
        // Zero padding is only used to keep the OS batch shape fixed. Padded
        // rows are never returned and a previous frame cannot enter this one.
        try{
            using var x=TensorFloat.CreateFromArray(Shape,sample);
            // The pinned corridor.onnx has a one-dimensional logit output.
            // Bind a fresh result for this evaluation. A failing batch must
            // not reuse any previous result or consult a WinRT output map.
            using var output=TensorFloat.Create(new long[]{Batch});
            try{
                binding.Bind("input",x);
                binding.Bind("logit",output);
                var record=session.Evaluate(binding,"");
                if(!record.Succeeded)throw new InvalidDataException("连线模型计算未完成。");
                var raw=output.GetAsVectorView();
                if(raw.Count!=Batch)throw new InvalidDataException("连线结果长度不符。");
                var scores=new float[count];
                for(int i=0;i<count;i++){
                    var value=raw[i];
                    if(!float.IsFinite(value))throw new InvalidDataException("连线结果无效。");
                    scores[i]=value;
                }
                return scores;
            }finally{
                binding.Clear();
            }
        }finally{
            Array.Clear(sample);
        }
    }

    public void Dispose()=>session.Dispose();
}

