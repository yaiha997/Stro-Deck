import concurrent.futures, ipaddress, json, socket, sys, uuid
from pychromecast.dial import get_device_info
def probe(host,local):
    try:
        with socket.create_connection((host,8009),timeout=.45,source_address=(local,0)): pass
        d=get_device_info(host,timeout=2)
        if d and d.uuid and d.cast_type=='cast':
            return dict(host=host,uuid=str(d.uuid),name=d.friendly_name,model=d.model_name)
    except Exception: pass
    return None
def discover(local,mask,previous='',identity='',lookup=probe):
    net=ipaddress.IPv4Network((local,mask),strict=False)
    if not net.is_private or net.num_addresses>256: return []
    hosts=[str(h) for h in net.hosts() if str(h)!=local]
    if identity:
        identity=str(uuid.UUID(identity))
        if previous in hosts:
            d=lookup(previous,local)
            if d and d['uuid']==identity: return [d]
        hosts=[h for h in hosts if h!=previous]
    with concurrent.futures.ThreadPoolExecutor(max_workers=24) as pool:
        found=[d for d in pool.map(lambda h:lookup(h,local),hosts) if d]
    return [d for d in found if not identity or d['uuid']==identity]
if __name__=='__main__':
    print(json.dumps(discover(*sys.argv[1:5]),ensure_ascii=True))
