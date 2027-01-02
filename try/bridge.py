"""Throwaway: gives Linux a Bluetooth chip on the pretend radio of the Android emulator (netsim). The radio first: Linux asks its
chip something the moment it is there, and Bumble's own bridge loses that question, because it does these two the other way round."""
import asyncio, logging
from bumble.transport import open_transport

async def main():
    async with await open_transport('android-netsim:name=linux') as radio, await open_transport('vhci') as linux:
        linux.source.set_packet_sink(radio.sink); radio.source.set_packet_sink(linux.sink)
        print('Linux has its chip', flush=True)
        await asyncio.get_running_loop().create_future()

logging.basicConfig(level='INFO')
asyncio.run(main())
