root="${XDG_CACHE_HOME:-$HOME/.cache}/atlyss-dual"
umask 077
mkdir -p "$root"
exec 9>"$root/lock"
flock -n 9 || exit 1
exec >>"$root/session.log" 2>&1
date -Is
scratch=$(mktemp -d "$root/run.XXXXXXXX")
display=
cleanup() {
    if [[ -n $display ]]; then
        kill "$display" 2>/dev/null || :
        wait "$display" || :
    fi
    rm -rf -- "$scratch"
}
trap cleanup EXIT
frames=$scratch/frames
mkdir -p "$frames"
config="${XDG_CONFIG_HOME:-$HOME/.config}/atlyss-dual"
mkdir -p "$config"
ln -s "$config" "$frames/controls"
env -u LD_PRELOAD -u MANGOHUD WAYLAND_DISPLAY=gamescope-secondary SDL_VIDEODRIVER=wayland \
    "$base/map-display" "$frames" 9>&- &
display=$!
for attempt in {1..100}; do
    [[ -e $frames/ready ]] && break
    kill -0 "$display" 2>/dev/null || break
    sleep .02
done
export THOR_MAP="Z:$frames"
