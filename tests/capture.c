// Developer-only build. Read a single requested frame immediately before presentation.
#include <SDL.h>
#include <stdio.h>
#include <unistd.h>
static void capture(SDL_Renderer *renderer) {
    if (!unlink("capture-next")) {
        int w, h;
        SDL_GetRendererOutputSize(renderer, &w, &h);
        unsigned char *rgba = SDL_malloc(w * h * 4);
        if (rgba && !SDL_RenderReadPixels(renderer, NULL, SDL_PIXELFORMAT_RGBA32, rgba, w * 4)) {
            FILE *file = fopen("capture.rgba.tmp", "wb");
            if (file) {
                fwrite(rgba, 4, w * h, file);
                fclose(file);
                rename("capture.rgba.tmp", "capture.rgba");
            }
        }
        SDL_free(rgba);
    }
    SDL_RenderPresent(renderer);
}
#define SDL_RenderPresent capture
#include "../presenter/display.c"
