using Core.Infra.Messaging;
using Core.Services.Asset;
using Core.Services.Data;

namespace Core.Infra.Module
{
    public abstract class BaseModule : IModule, IInternalModule
    {
        protected IAssetService Assets { get; }
        protected IRecordService Records { get; }
        protected IBroadcaster Broadcaster { get; } = new Broadcaster();
        IBroadcaster IInternalModule.Broadcaster => Broadcaster;

        protected BaseModule(IAssetService assets, IRecordService records)
        {
            Assets = assets;
            Records = records;
        }

        public abstract void Dispose();

        public abstract void Start();
    }
}
