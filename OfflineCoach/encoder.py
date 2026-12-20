import onnx, numpy as np
from onnx import helper as h, numpy_helper as nh, TensorProto as T
m=onnx.load('whisper.onnx')
g=m.graph
for x in g.initializer:
    if x.name=='embed_positions.weight':
        x.CopyFrom(nh.from_array(nh.to_array(x)[:160].copy(),x.name))
# Whisper log-mel transform with periodic Hann window. Input padded to 3.2s.
def const(name,arr):
    g.initializer.append(nh.from_array(np.asarray(arr,dtype='f'),name))
nodes=[]
def op(kind,name,*args,**kw):
    nodes.append(h.make_node(kind,list(args),[name],**kw))
t=np.arange(400)
dft=np.exp(2j*np.pi*np.arange(201)[:,None]*t/400)*np.hanning(401)[:-1]
for name,bank in [('re',dft.real),('im',dft.imag)]:
    const(name,bank[:,None,:])
    op('Conv',name+'x','wave',name,strides=[160],pads=[200,40])
    op('Mul',name+'2',name+'x',name+'x')
op('Add','power','re2','im2')
f=np.linspace(0,15+np.log(8)/np.log(6.4)*27,82)
edges=np.where(f<15,f*200/3,1000*np.exp((f-15)*np.log(6.4)/27))
r=edges[:,None]-np.arange(201)*40
w=np.maximum(0,np.minimum(-r[:-2]/np.diff(edges)[:-1,None],r[2:]/np.diff(edges)[1:,None]))
const('filters',(w*2/(edges[2:]-edges[:-2])[:,None])[:,:,None])
op('Conv','bands','power','filters')
for k,v in [('floor',1e-10),('scale',1/np.log(10)),('range',8),('offset',4),('factor',.25)]:const(k,v)
op('Max','safe','bands','floor')
op('Log','ln','safe')
op('Mul','lg','ln','scale')
op('ReduceMax','peak','lg',keepdims=1)
op('Sub','low','peak','range')
op('Max','limited','lg','low')
op('Add','shift','limited','offset')
op('Mul','input_features','shift','factor')
del g.input[:];g.input.append(h.make_tensor_value_info('wave',T.FLOAT,[1,1,51200]))
end='/layers.2/Add_1_output_0'
keep=list(g.node)[:next(i for i,n in enumerate(g.node) if end in n.output)+1]
del g.node[:];g.node.extend(nodes+keep)
used={v for node in g.node for v in node.input}
weights=[i for i in g.initializer if i.name in used]
del g.initializer[:];g.initializer.extend(weights)
del g.output[:];g.output.append(h.make_tensor_value_info(end,T.FLOAT,[1,160,384]))
del g.value_info[:]
onnx.checker.check_model(m)
onnx.save(m,'win/multilingual.onnx')
