"""Throwaway: a Bluetooth chip for Linux that is not there, and phones near it that are not there either.
Bumble plays the chip, the air and the phones' radio side. What a phone says comes from the Android app's own code.
   radio.py <the phone program>      then one command a line, as JSON:
   {"do": "phone", "id": "a", "name": "Pixel 8", "key": "hex", "answer": "SAVED", "file": "where the vault goes", "drop": 20000}
   {"do": "off", "id": "a"}"""
import asyncio, json, logging, struct, sys, time
from bumble.controller import Controller
from bumble.core import UUID, AdvertisingData
from bumble.device import Device
from bumble.gatt import Characteristic, CharacteristicValue, Service
from bumble.hci import Address, HCI_ErrorCode, HCI_StatusReturnParameters, LeFeatureMask
from bumble.host import Host
from bumble.link import LocalLink
from bumble.transport import open_transport
from bumble.transport.common import AsyncPipeSink

logging.basicConfig(level='WARNING', stream=sys.stderr)
SERVICE, TO_PHONE, FROM_PHONE = (UUID(f'6f80000{n}-d43a-434d-aa74-9483d9ac3c88') for n in (1, 2, 3))
phones, count = {}, 0
say = lambda *what: print(time.strftime('%H:%M:%S'), *what, flush=True)


class Phone:
    async def start(self, air, c):
        global count
        count += 1
        self.id, self.drop, self.link, self.got, self.file = c['id'], c.get('drop'), None, 0, c['file']
        controller = Controller(self.id, link=air, public_address=f'00:11:22:33:44:{count:02X}')
        # An address as phones have them: made up, and another one each time.
        self.device = Device(name='phone', address=Address(f'5A:11:22:33:44:{count:02X}'), host=Host(controller, AsyncPipeSink(controller)))
        self.to = Characteristic(TO_PHONE, Characteristic.Properties.WRITE, Characteristic.Permissions.WRITEABLE, CharacteristicValue(write=self.wrote))
        self.frm = Characteristic(FROM_PHONE, Characteristic.Properties.INDICATE, Characteristic.Permissions.READABLE, b'')
        self.frm.on('subscription', self.subscribed)
        self.device.add_service(Service(SERVICE, [self.to, self.frm]))
        self.device.on('connection', self.connected)
        await self.device.power_on()
        self.program = await asyncio.create_subprocess_exec(sys.argv[1], c['key'], c['name'], c.get('answer', 'SAVED'), c['file'],
                                                            stdin=asyncio.subprocess.PIPE, stdout=asyncio.subprocess.PIPE)
        self.reading = asyncio.create_task(self.read())
        await self.device.start_advertising(auto_restart=True, advertising_interval_min=100, advertising_interval_max=100, advertising_data=bytes(AdvertisingData([
            (AdvertisingData.FLAGS, bytes([6])), (AdvertisingData.COMPLETE_LIST_OF_128_BIT_SERVICE_CLASS_UUIDS, bytes(SERVICE))])))
        say(self.id, 'shows itself')

    def frame(self, kind, data=b''): self.program.stdin.write(kind + struct.pack('>I', len(data)) + data)

    def connected(self, link):
        self.link, self.got = link, 0
        say(self.id, 'connected by', link.peer_address)
        link.on('disconnection', self.disconnected)

    def disconnected(self, reason):
        say(self.id, 'disconnected', reason)
        self.link = None
        self.frame(b'C')

    def subscribed(self, link, notify, indicate):
        say(self.id, 'subscribed' if indicate else 'unsubscribed', f'mtu {link.att_mtu}')
        self.frame(b'O' if indicate else b'C')

    def wrote(self, link, value):
        self.got += len(value)
        self.frame(b'D', bytes(value))
        if self.drop and self.got >= self.drop:
            self.drop = None
            say(self.id, 'drops the link now')
            asyncio.create_task(link.disconnect())

    async def read(self):
        out = self.program.stdout
        try:
            while True:
                kind, size = struct.unpack('>cI', await out.readexactly(5))
                data = await out.readexactly(size)
                if kind == b'D' and self.link:
                    for at in range(0, size, self.link.att_mtu - 3):
                        await self.device.indicate_subscriber(self.link, self.frm, data[at:at + self.link.att_mtu - 3])
                elif kind == b'C' and self.link: await self.link.disconnect()
                elif kind in b'SE': say(self.id, 'says', data.decode())
        except asyncio.IncompleteReadError: say(self.id, 'its program ended')
        except Exception as e: say(self.id, 'BROKE', type(e).__name__, e)

    async def off(self):
        await self.device.stop_advertising()
        if self.link: await self.link.disconnect()
        self.reading.cancel()
        if self.program.returncode is None: self.program.kill()
        say(self.id, 'is off')


async def main():
    air = LocalLink()
    async with await open_transport('vhci') as linux:
        chip = Controller('linux', host_source=linux.source, host_sink=linux.sink, link=air, public_address='00:11:22:33:44:00')
        # With either of these a chip has to say "connected" in the newer way, and Linux waits for that. Bumble has only the old one: 20 seconds lost each time.
        chip.le_features &= ~(LeFeatureMask.LL_PRIVACY | LeFeatureMask.LE_EXTENDED_ADVERTISING)
        # Linux searches under a made-up address and connects under its own. Bumble would send everything from the made-up one.
        chip.random_address = Address('00:11:22:33:44:00', Address.PUBLIC_DEVICE_ADDRESS)
        chip.on_hci_le_set_random_address_command = lambda _: HCI_StatusReturnParameters(HCI_ErrorCode.SUCCESS)
        say('the chip is there')
        commands = asyncio.StreamReader()
        await asyncio.get_running_loop().connect_read_pipe(lambda: asyncio.StreamReaderProtocol(commands), sys.stdin)
        while line := await commands.readline():
            c = json.loads(line)
            try:
                if c['do'] == 'phone': phones[c['id']] = p = Phone(); await p.start(air, c)
                else: await phones.pop(c['id']).off()
            except Exception as e: say(c['id'], 'BROKE', type(e).__name__, e)

asyncio.run(main())
