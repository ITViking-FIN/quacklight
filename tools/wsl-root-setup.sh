#!/bin/bash
# Run as root inside WSL Debian: installs what a QMK build for the NUC126 needs.
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -y -qq git make python3 python3-pip python3-venv \
    gcc-arm-none-eabi binutils-arm-none-eabi libnewlib-arm-none-eabi \
    gcc g++ unzip zip curl ca-certificates >/dev/null
arm-none-eabi-gcc --version | head -1
python3 --version
