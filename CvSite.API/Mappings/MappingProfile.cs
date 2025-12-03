using System;
using System.Collections.Generic;
using AutoMapper;
using CvSite.API.Dtos;
using Octokit;

namespace CvSite.API.Mappings
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            CreateMap<Repository, RepositoryDto>()
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name))
                .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Description))
                .ForMember(dest => dest.HtmlUrl, opt => opt.MapFrom(src => src.HtmlUrl))
                .ForMember(dest => dest.Language, opt => opt.MapFrom(src => src.Language))
                .ForMember(dest => dest.StargazersCount, opt => opt.MapFrom(src => src.StargazersCount))
                .ForMember(dest => dest.ForksCount, opt => opt.MapFrom(src => src.ForksCount))
                .ForMember(dest => dest.UpdatedAt, opt => opt.MapFrom(src => src.UpdatedAt))
                .ForMember(dest => dest.Homepage, opt => opt.MapFrom(src => src.Homepage))
                .ForMember(dest => dest.Languages, opt => opt.Ignore())
                .ForMember(dest => dest.PullRequestCount, opt => opt.Ignore())
                .ForMember(dest => dest.LatestCommit, opt => opt.Ignore());
        }
    }
}
