"""
serial_to_udp.py
Reads lines from the Arduino and forwards them to Unity over UDP.

Setup (once):   pip install pyserial
Run:            python serial_to_udp.py COM5
Leave this window open while Unity is in Play mode. Ctrl+C to stop.
"""
import socket
import sys

import serial  # from the pyserial package

PORT = sys.argv[1] if len(sys.argv) > 1 else "COM5"
BAUD = 9600
UNITY = ("127.0.0.1", 5005)

try:
    ser = serial.Serial(PORT, BAUD, timeout=1)
except serial.SerialException as e:
    print(f"Could not open {PORT}: {e}")
    print("If Python can't open it either, the problem is the port name, driver, cable or board, not Unity.")
    sys.exit(1)

sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
print(f"Reading {PORT} at {BAUD} baud, sending to Unity on UDP {UNITY[1]}. Ctrl+C to stop.")

count = 0
try:
    while True:
        line = ser.readline()
        if not line:
            continue
        sock.sendto(line, UNITY)
        count += 1
        if count % 20 == 1:  # print about once a second so you can see it working
            print(line.decode(errors="replace").strip())
except KeyboardInterrupt:
    pass
finally:
    ser.close()
    print("Stopped.")
