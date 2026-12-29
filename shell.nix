{ pkgs ? import <nixpkgs> {} }:
let
  cross = pkgs.pkgsCross.aarch64-multiplatform;
in pkgs.mkShellNoCC {
  packages = with pkgs; [ stdenv.cc mono curl unzip gnutar gzip python3 pkg-config SDL2 patchelf cross.stdenv.cc openssh ];
  SDL_INCLUDE = "${pkgs.lib.getDev pkgs.SDL2}/include/SDL2";
  SDL_LIB = toString ./out/sys;
}
