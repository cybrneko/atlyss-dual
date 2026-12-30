#include <SDL.h>
#include <signal.h>
#include <stdio.h>
#include <unistd.h>

enum { Width = 1024, Height = 768 };
enum { PanelWidth = 1240, PanelHeight = 1080 };
#include "touch.h"
static unsigned char pixels[PanelWidth * PanelHeight * 4];

static SDL_Texture *background(SDL_Renderer *renderer, const char *file) {
    FILE *input = fopen(file, "rb");
    if (!input) return NULL;
    size_t bytes = fread(pixels, 1, sizeof pixels, input);
    fclose(input);
    unlink(file);
    if (bytes != sizeof pixels) return NULL;
    SDL_Texture *result = SDL_CreateTexture(renderer, SDL_PIXELFORMAT_RGBA32,
        SDL_TEXTUREACCESS_STATIC, PanelWidth, PanelHeight);
    if (result && SDL_UpdateTexture(result, NULL, pixels, PanelWidth * 4)) {
        SDL_DestroyTexture(result);
        return NULL;
    }
    return result;
}

static int draw(SDL_Renderer *renderer, SDL_Texture *backdrop) {
    if (SDL_RenderClear(renderer)) return -1;
    if (!backdrop) return 0;
    return SDL_RenderCopyEx(renderer, backdrop, NULL, NULL, 0, NULL, SDL_FLIP_VERTICAL);
}
static volatile sig_atomic_t done;

static void stop(int sig) {
    (void)sig;
    done = 1;
}

int main(int argc, char **argv) {
    if (argc != 2 || chdir(argv[1])) return 1;
    SDL_SetHint(SDL_HINT_TOUCH_MOUSE_EVENTS, "0");
    SDL_SetHint(SDL_HINT_MOUSE_TOUCH_EVENTS, "0");
    struct touchpad pad = { .socket = -1 };
    if (SDL_Init(SDL_INIT_VIDEO)) goto error;
    SDL_Window *window = SDL_CreateWindow("ATLYSS Map", 0, 0, 1240, 1080,
        SDL_WINDOW_FULLSCREEN_DESKTOP | SDL_WINDOW_BORDERLESS);
    if (!window) goto error;
    SDL_ShowCursor(SDL_DISABLE);
    SDL_Renderer *renderer = SDL_CreateRenderer(window, -1, SDL_RENDERER_ACCELERATED);
    if (!renderer) goto error;
    SDL_Texture *texture = SDL_CreateTexture(renderer, SDL_PIXELFORMAT_RGBA32,
        SDL_TEXTUREACCESS_STREAMING, Width, Height);
    if (!texture) goto error;
    SDL_SetRenderDrawColor(renderer, 28, 24, 34, 255);
    SDL_RenderClear(renderer);
    SDL_RenderPresent(renderer);
    signal(SIGTERM, stop);
    signal(SIGINT, stop);
    // Advertise the reusable pixel slot before Unity negotiates the session.
    FILE *slot = fopen("slot", "wb");
    if (!slot) goto error;
    fclose(slot);
    FILE *ready = fopen("ready", "w");
    if (!ready) return 1;
    fclose(ready);
    unsigned count = 0;
    SDL_Texture *stone = NULL, *idle = NULL;
    int playing = 0;
    if (SDL_SetTextureBlendMode(texture, SDL_BLENDMODE_BLEND)) goto error;
    while (!done) {
        SDL_Event event;
        while (SDL_PollEvent(&event)) {
            if (event.type == SDL_QUIT) done = 1;
            touch_event(&pad, &event);
        }
        int refresh = 0;
        if (!idle && !access("idle", F_OK)) {
            stone = background(renderer, "stone");
            idle = background(renderer, "idle");
            fprintf(stderr, "Backdrop stone=%d eye=%d\n", !!stone, !!idle);
            refresh = 1;
        }
        if (!access("blank", F_OK)) {
            unlink("frame");
            unlink("blank");
            playing = 0;
            refresh = 1;
        }
        if (refresh && !playing) {
            if (draw(renderer, idle)) goto error;
            SDL_RenderPresent(renderer);
        }
        FILE *file = fopen("frame", "rb");
        if (!file) {
            if (SDL_WaitEventTimeout(&event, 8)) {
                if (event.type == SDL_QUIT) break;
                touch_event(&pad, &event);
            }
            continue;
        }
        // An empty marker commits the slot. The r1 plugin instead sends
        // pixels in frame itself. Acknowledge either format after the read.
        size_t bytes = fread(pixels, 1, Width * Height * 4, file);
        int marker = !bytes && feof(file);
        fclose(file);
        if (marker) {
            FILE *input = fopen("slot", "rb");
            if (input) {
                bytes = fread(pixels, 1, Width * Height * 4, input);
                fclose(input);
            }
        }
        unlink("frame");
        if (bytes != Width * Height * 4) continue;
        playing = 1;
        int w, h;
        SDL_GetRendererOutputSize(renderer, &w, &h);
        int side = SDL_min(w, h * Width / Height);
        int height = side * Height / Width;
        SDL_Rect dest = {(w-side)/2, (h-height)/2, side, height};
        if (SDL_UpdateTexture(texture, NULL, pixels, Width*4) ||
            draw(renderer, stone) ||
            SDL_RenderCopyEx(renderer, texture, NULL, &dest, 0, NULL, SDL_FLIP_VERTICAL)) goto error;
        SDL_RenderPresent(renderer);
        if (++count == 1) fprintf(stderr, "Map output %dx%d\n", w, h);
    }
    unlink("ready");
    if (pad.socket >= 0) close(pad.socket);
    SDL_DestroyTexture(stone);
    SDL_DestroyTexture(idle);
    SDL_DestroyTexture(texture);
    SDL_DestroyRenderer(renderer);
    SDL_DestroyWindow(window);
    SDL_Quit();
    return 0;
error:
    unlink("ready");
    fprintf(stderr, "Map display: %s\n", SDL_GetError());
    SDL_Quit();
    return 1;
}
