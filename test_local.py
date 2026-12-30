import socket
import subprocess
import threading
import time
import paramiko
import logging

logging.getLogger("paramiko.transport").setLevel(logging.CRITICAL)

key = paramiko.RSAKey.generate(2048)

class Server(paramiko.ServerInterface):
    def check_auth_password(self, username, password):
        if (username, password) == ('alice', 'sample'):
            return paramiko.AUTH_SUCCESSFUL
        return paramiko.AUTH_FAILED

    def get_allowed_auths(self, username):
        return 'password'

    def check_channel_direct_tcpip_request(self, chanid, origin, destination):
        if destination == ('www.msftconnecttest.com', 80):
            return paramiko.OPEN_SUCCEEDED
        return paramiko.OPEN_FAILED_ADMINISTRATIVELY_PROHIBITED

def handle(client):
    with paramiko.Transport(client) as transport:
        transport.add_server_key(key)
        try:
            transport.start_server(server=Server())
            channel = transport.accept(15)
            if channel:
                channel.settimeout(5)
                if channel.recv(1024).startswith(b'HEAD '):
                    channel.sendall(b'HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n')
                    time.sleep(0.1)
        except (EOFError, paramiko.SSHException, OSError):
            pass

def serve(listener):
    while True:
        client, _ = listener.accept()
        threading.Thread(target=handle, args=(client,), daemon=True).start()

listener = socket.socket()
listener.bind(('127.0.0.1', 0))
listener.listen()
threading.Thread(target=serve, args=(listener,), daemon=True).start()
subprocess.run(['./LocalTest.exe', str(listener.getsockname()[1])], check=True, timeout=45)
